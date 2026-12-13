/*
 * Copyright (c) 2010-2026 GraphDefined GmbH <achim.friedland@graphdefined.com>
 * This file is part of Styx <https://www.github.com/Vanaheimr/Styx>
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

#region Usings

using System.Text;
using System.Diagnostics.CodeAnalysis;

#endregion

namespace org.GraphDefined.Vanaheimr.Illias
{

    /// <summary>
    /// Per-call budgets for a single encoded COSE item, so that a small or
    /// hostile input cannot unfold into unbounded work before a single
    /// signature is checked. The defaults are those of Vanaheimr COSE
    /// 0.17.0 (DEFAULT_COSE_LIMITS) and can be tightened per call. Zero
    /// disallows the resource.
    /// </summary>
    public sealed class COSEParseLimits
    {

        #region Data

        /// <summary>
        /// The hard ceiling of the nesting depth.
        /// </summary>
        public const Int32 DepthCeiling = 64;

        private readonly Int64 maxMessageBytes    = 32 * 1024 * 1024;
        private readonly Int32 maxDepth           = 64;
        private readonly Int64 maxItems           = 65_536;
        private readonly Int32 maxSignatures      = 64;
        private readonly Int32 maxRecipients      = 128;
        private readonly Int32 maxRecipientDepth  = 8;

        #endregion

        #region Properties

        /// <summary>
        /// The whole input before decoding, or the encoded size of a supplied
        /// CBOR value. Default: 32 MiB.
        /// </summary>
        public Int64 MaxMessageBytes
        {
            get => maxMessageBytes;
            init => maxMessageBytes = NonNegative(value, nameof(MaxMessageBytes));
        }

        /// <summary>
        /// The CBOR nesting depth, with the root at zero. Default and hard
        /// ceiling: 64.
        /// </summary>
        public Int32 MaxDepth
        {
            get => maxDepth;
            init => maxDepth = NonNegative(value, nameof(MaxDepth)) <= DepthCeiling
                                   ? value
                                   : throw new ArgumentOutOfRangeException(nameof(MaxDepth), value, $"{nameof(MaxDepth)} cannot exceed {DepthCeiling} levels!");
        }

        /// <summary>
        /// The CBOR data items of the outer tree, counting every tag, map key
        /// and value, array element and the root. Default: 65,536.
        /// </summary>
        public Int64 MaxItems
        {
            get => maxItems;
            init => maxItems = NonNegative(value, nameof(MaxItems));
        }

        /// <summary>
        /// The signatures of a COSE_Sign message, or the signature of a
        /// COSE_Sign1 message together with its countersignatures under the
        /// labels 7 and 11. Default: 64.
        /// </summary>
        public Int32 MaxSignatures
        {
            get => maxSignatures;
            init => maxSignatures = NonNegative(value, nameof(MaxSignatures));
        }

        /// <summary>
        /// The recipients of a COSE_Encrypt or COSE_Mac message, or of a
        /// standalone COSE_recipient, counted across all branches.
        /// Default: 128.
        /// </summary>
        public Int32 MaxRecipients
        {
            get => maxRecipients;
            init => maxRecipients = NonNegative(value, nameof(MaxRecipients));
        }

        /// <summary>
        /// The levels of recipients, counting the outermost as level one.
        /// Default: 8.
        /// </summary>
        public Int32 MaxRecipientDepth
        {
            get => maxRecipientDepth;
            init => maxRecipientDepth = NonNegative(value, nameof(MaxRecipientDepth));
        }

        /// <summary>
        /// The default limits.
        /// </summary>
        public static COSEParseLimits Default { get; } = new ();

        #endregion


        #region (internal) Exceeded(Actual, Maximum, Name, out ErrorResponse)

        /// <summary>
        /// Whether the given amount exceeds its limit, with the error to report.
        /// </summary>
        internal static Boolean Exceeded(Int64                             Actual,
                                         Int64                             Maximum,
                                         String                            Name,
                                         [NotNullWhen(true)] out String?   ErrorResponse)
        {

            ErrorResponse = Actual > Maximum
                                ? $"COSE {Name} limit exceeded (maximum {Maximum})!"
                                : null;

            return ErrorResponse is not null;

        }

        #endregion

        #region (internal) TryRead   (Data, Limits, out CBOR, out ErrorResponse)

        /// <summary>
        /// Decode a COSE item within the limits: its size is checked before
        /// decoding, its items and depth while decoding.
        /// </summary>
        internal static Boolean TryRead(ReadOnlySpan<Byte>                Data,
                                        COSEParseLimits?                  Limits,
                                        out CBORValue                     CBOR,
                                        [NotNullWhen(false)] out String?  ErrorResponse,
                                        out CBORException?                Cause)
        {

            var limits = Limits ?? Default;

            CBOR  = CBORValue.Null;
            Cause = null;

            if (Exceeded(Data.Length, limits.MaxMessageBytes, "message size", out ErrorResponse))
                return false;

            // The reader counts nested containers rather than levels below
            // the root, so it is given one level more; the exact depth is
            // checked afterwards, as for a supplied value.
            if (!COSECodec.TryDecode(Data,
                                     new CBORReaderOptions {
                                         MaxDepth = limits.MaxDepth + 1,
                                         MaxItems = limits.MaxItems
                                     },
                                     out CBOR,
                                     out ErrorResponse,
                                     out Cause))
            {
                return false;
            }

            var minimumBytes = 0L;
            var items        = 0L;

            return Inspect(CBOR, 0, limits, ref items, ref minimumBytes, out ErrorResponse);

        }

        #endregion

        #region (internal) TryInspect(CBOR, Limits, out ErrorResponse)

        /// <summary>
        /// Guard a value that was decoded elsewhere, before it is copied or
        /// re-encoded: its depth, items and encoded size.
        /// </summary>
        internal static Boolean TryInspect(CBORValue                         CBOR,
                                           COSEParseLimits?                  Limits,
                                           [NotNullWhen(false)] out String?  ErrorResponse,
                                           out CBORException?                Cause)
        {

            Cause = null;

            var limits       = Limits ?? Default;
            var minimumBytes = 0L;
            var items        = 0L;

            if (!Inspect(CBOR, 0, limits, ref items, ref minimumBytes, out ErrorResponse))
                return false;

            // No original wire length is available: the encoded size,
            // including the CBOR heads, is the measure.
            Int64 encodedSize;

            try
            {
                encodedSize = CBOR.ToByteArray(new CBORWriterOptions { MaxDepth = limits.MaxDepth + 1 }).LongLength;
            }
            catch (CBORException e)
            {
                ErrorResponse = e.Message;
                Cause         = e;
                return false;
            }

            return !Exceeded(encodedSize, limits.MaxMessageBytes, "message size", out ErrorResponse);

        }

        #endregion


        #region (private) Inspect(Item, Depth, Limits, ref Items, ref MinimumBytes, out ErrorResponse)

        private static Boolean Inspect(CBORValue                         Item,
                                       Int32                             Depth,
                                       COSEParseLimits                   Limits,
                                       ref Int64                         Items,
                                       ref Int64                         MinimumBytes,
                                       [NotNullWhen(false)] out String?  ErrorResponse)
        {

            if (Exceeded(Depth,  Limits.MaxDepth, "nesting depth", out ErrorResponse) ||
                Exceeded(++Items, Limits.MaxItems, "item count",    out ErrorResponse))
            {
                return false;
            }

            MinimumBytes += 1;

            if (Item.Kind == CBORValueKind.ByteString)
                MinimumBytes += Item.AsBytes().LongLength;

            else if (Item.Kind == CBORValueKind.TextString)
                MinimumBytes += Encoding.UTF8.GetByteCount(Item.AsText());

            if (Exceeded(MinimumBytes, Limits.MaxMessageBytes, "message size", out ErrorResponse))
                return false;

            switch (Item.Kind)
            {

                case CBORValueKind.Array:
                    foreach (var child in Item.AsArray())
                        if (!Inspect(child, Depth + 1, Limits, ref Items, ref MinimumBytes, out ErrorResponse))
                            return false;
                    break;

                case CBORValueKind.Map:
                    foreach (var entry in Item.AsMap())
                        if (!Inspect(entry.Key,   Depth + 1, Limits, ref Items, ref MinimumBytes, out ErrorResponse) ||
                            !Inspect(entry.Value, Depth + 1, Limits, ref Items, ref MinimumBytes, out ErrorResponse))
                            return false;
                    break;

                case CBORValueKind.Tagged:
                    return Inspect(Item.UntaggedValue, Depth + 1, Limits, ref Items, ref MinimumBytes, out ErrorResponse);

            }

            ErrorResponse = null;
            return true;

        }

        #endregion

        #region (private) NonNegative(Value, Name)

        private static T NonNegative<T>(T Value, String Name) where T : System.Numerics.INumber<T>

            => T.IsNegative(Value)
                   ? throw new ArgumentOutOfRangeException(Name, Value, $"{Name} must not be negative!")
                   : Value;

        #endregion

    }

}
