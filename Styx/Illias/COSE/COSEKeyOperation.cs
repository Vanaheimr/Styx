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
    /// The registered key operations of a COSE key, its "key_ops" (label 4)
    /// [RFC 9052, Section 7.1, Table 5]. A key without key_ops may be used for
    /// anything its key type and algorithm allow; a key with key_ops only for
    /// the operations it lists.
    /// </summary>
    public enum COSEKeyOperation
    {

        /// <summary>
        /// Compute a digital signature.
        /// </summary>
        Sign        =  1,

        /// <summary>
        /// Verify a digital signature.
        /// </summary>
        Verify      =  2,

        /// <summary>
        /// Encrypt content.
        /// </summary>
        Encrypt     =  3,

        /// <summary>
        /// Decrypt content and verify its integrity.
        /// </summary>
        Decrypt     =  4,

        /// <summary>
        /// Encrypt a key.
        /// </summary>
        WrapKey     =  5,

        /// <summary>
        /// Decrypt a key and verify its integrity.
        /// </summary>
        UnwrapKey   =  6,

        /// <summary>
        /// Derive a key.
        /// </summary>
        DeriveKey   =  7,

        /// <summary>
        /// Derive bits not to be used as a key.
        /// </summary>
        DeriveBits  =  8,

        /// <summary>
        /// Create a MAC value.
        /// </summary>
        MacCreate   =  9,

        /// <summary>
        /// Verify a MAC value.
        /// </summary>
        MacVerify   = 10

    }

}
