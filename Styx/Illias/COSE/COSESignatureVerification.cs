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

namespace org.GraphDefined.Vanaheimr.Illias
{

    /// <summary>
    /// The outcome of one signature of a COSE_Sign message against every
    /// key given to COSESign.VerifySignatures, in the order of the keys.
    /// It holds no key material.
    /// </summary>
    /// <param name="SignatureIndex">The index of the signature in wire order.</param>
    /// <param name="Results">One result per key, in the order the keys were given.</param>
    public sealed record COSESignatureVerification(Int32                               SignatureIndex,
                                                   IReadOnlyList<COSEKeyVerification>  Results);

    /// <summary>
    /// The outcome of one signature against one key.
    /// </summary>
    /// <param name="KeyIndex">The index of the key in the order the keys were given.</param>
    /// <param name="Verified">Whether the key verified the signature.</param>
    /// <param name="ErrorResponse">Why it did not, or null.</param>
    public sealed record COSEKeyVerification(Int32    KeyIndex,
                                             Boolean  Verified,
                                             String?  ErrorResponse);

}
