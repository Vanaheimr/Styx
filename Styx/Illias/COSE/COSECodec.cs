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

using System.Diagnostics.CodeAnalysis;

#endregion

namespace org.GraphDefined.Vanaheimr.Illias
{

    /// <summary>
    /// The CBOR codec as the COSE classes use it: a failure of the codec
    /// leaves them as a COSEException, with the CBORException as its inner
    /// exception, so that a caller catches one exception type and still
    /// sees what the codec refused. Vanaheimr COSE 0.17.0 does the same
    /// with its CoseError and the CborError as its cause.
    /// </summary>
    internal static class COSECodec
    {

        #region TryDecode(Data, Options, out Value, out ErrorResponse, out Cause)

        /// <summary>
        /// Decode a single CBOR data item, keeping the codec's exception.
        /// </summary>
        internal static Boolean TryDecode(ReadOnlySpan<Byte>                Data,
                                          CBORReaderOptions?                Options,
                                          out CBORValue                     Value,
                                          [NotNullWhen(false)] out String?  ErrorResponse,
                                          out CBORException?                Cause)
        {

            try
            {
                Value          = CBORValue.Parse(Data, Options);
                ErrorResponse  = null;
                Cause          = null;
                return true;
            }
            catch (CBORException e)
            {
                Value          = CBORValue.Null;
                ErrorResponse  = e.Message;
                Cause          = e;
                return false;
            }
            catch (OverflowException e)
            {
                Value          = CBORValue.Null;
                ErrorResponse  = e.Message;
                Cause          = new CBORException(e.Message, e);
                return false;
            }

        }

        #endregion

        #region Encode(Value, Options = null)

        /// <summary>
        /// Encode a COSE structure; a refusal of the codec becomes a COSEException.
        /// </summary>
        internal static Byte[] Encode(CBORValue           Value,
                                      CBORWriterOptions?  Options = null)
        {

            try
            {
                return Value.ToByteArray(Options);
            }
            catch (CBORException e)
            {
                throw new COSEException(e.Message, e);
            }

        }

        #endregion

        #region CauseOf(Exception)

        /// <summary>
        /// The codec's exception behind the given one, if any.
        /// </summary>
        internal static CBORException? CauseOf(Exception? Exception)
        {

            for (var current = Exception; current is not null; current = current.InnerException)
                if (current is CBORException codec)
                    return codec;

            return null;

        }

        #endregion

        #region Failure(ErrorResponse, Cause)

        /// <summary>
        /// The COSEException for a failed parse, carrying the codec's
        /// exception when the codec was the reason.
        /// </summary>
        internal static COSEException Failure(String           ErrorResponse,
                                              CBORException?   Cause)

            => Cause is null
                   ? new COSEException(ErrorResponse)
                   : new COSEException(ErrorResponse, Cause);

        #endregion

    }

}
