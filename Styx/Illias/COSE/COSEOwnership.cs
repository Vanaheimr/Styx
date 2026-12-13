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
    /// How the COSE classes own their bytes: a message, header bucket, key or
    /// certificate hash copies every byte array and every nested CBOR byte
    /// string it is given, and hands out copies, so that neither the caller's
    /// input nor a returned array can change it after the fact. Lists are
    /// handed out read-only. Vanaheimr COSE 0.17.0 freezes its objects the
    /// same way.
    /// </summary>
    internal static class COSEOwnership
    {

        #region CopyBytes(Bytes)

        /// <summary>
        /// A copy of the given bytes, or null.
        /// </summary>
        [return: NotNullIfNotNull(nameof(Bytes))]
        internal static Byte[]? CopyBytes(Byte[]? Bytes)

            => Bytes?.AsSpan().ToArray();

        #endregion

        #region CopyValue(Value)

        /// <summary>
        /// A deep copy of the given CBOR value: every byte string, array, map
        /// and tag is new, while text and numbers, being immutable, are shared.
        /// Map order and duplicate keys are kept as they are.
        /// </summary>
        internal static CBORValue CopyValue(CBORValue Value)

            => Value.Kind switch {
                   CBORValueKind.ByteString  => CBORValue.FromBytes(Value.AsBytes().AsSpan().ToArray()),
                   CBORValueKind.Array       => CBORValue.FromArray(Value.AsArray().Select(CopyValue)),
                   CBORValueKind.Map         => CBORValue.FromMap  (Value.AsMap().  Select(CopyEntry)),
                   CBORValueKind.Tagged      => CBORValue.Tagged   (Value.Tag, CopyValue(Value.UntaggedValue)),
                   _                         => Value
               };

        #endregion

        #region CopyEntry(Entry)

        /// <summary>
        /// A deep copy of a CBOR map entry.
        /// </summary>
        internal static KeyValuePair<CBORValue, CBORValue> CopyEntry(KeyValuePair<CBORValue, CBORValue> Entry)

            => new (CopyValue(Entry.Key),
                    CopyValue(Entry.Value));

        #endregion

        #region ReadOnly(Items)

        /// <summary>
        /// The given items as a list no caller can change, not even by a cast.
        /// </summary>
        internal static IReadOnlyList<T> ReadOnly<T>(IEnumerable<T> Items)

            => Array.AsReadOnly(Items.ToArray());

        #endregion

    }

}
