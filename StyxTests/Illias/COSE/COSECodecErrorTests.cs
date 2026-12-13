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

using org.GraphDefined.Vanaheimr.Illias;

#endregion

namespace org.GraphDefined.Vanaheimr.Illias.Tests
{

    /// <summary>
    /// A refusal of the CBOR codec leaves the COSE classes as a
    /// COSEException, with the CBORException as its inner exception, as
    /// Vanaheimr COSE 0.17.0 wraps its CborError in a CoseError.
    /// </summary>
    [TestFixture]
    public class COSECodecErrorTests
    {

        #region Helpers

        private static readonly Byte[]     malformed  = [ 0xff ];
        private static readonly CBORValue  empty      = CBORValue.FromBytes([]);
        private static readonly CBORValue  headers    = CBORValue.FromMap([]);

        private static void ExpectCodecFailure(Action Operation)
        {

            var exception = Assert.Throws<COSEException>(() => Operation())!;

            Assert.That(exception.InnerException,  Is.InstanceOf<CBORException>());
            Assert.That(exception.Message,         Does.Contain(exception.InnerException!.Message));

        }

        #endregion


        #region A_CBOR_decoding_failure_is_kept_by_every_parser()

        [Test]
        public void A_CBOR_decoding_failure_is_kept_by_every_parser()
        {

            ExpectCodecFailure(() => COSEKey.     Parse(malformed));
            ExpectCodecFailure(() => COSESign.    Parse(malformed));
            ExpectCodecFailure(() => COSESign1.   Parse(malformed));
            ExpectCodecFailure(() => COSEMac.     Parse(malformed));
            ExpectCodecFailure(() => COSEMac0.    Parse(malformed));
            ExpectCodecFailure(() => COSEEncrypt. Parse(malformed));
            ExpectCodecFailure(() => COSEEncrypt0.Parse(malformed));

            // TryParse still answers without throwing.
            Assert.That(COSEMac0.TryParse(malformed, out _, out var errorResponse),  Is.False);
            Assert.That(errorResponse,                                               Is.Not.Empty);

        }

        #endregion

        #region Failures_inside_protected_headers_are_kept_including_during_encoding()

        [Test]
        public void Failures_inside_protected_headers_are_kept_including_during_encoding()
        {

            ExpectCodecFailure(() => COSEHeaders.ParseProtected([ 0x41 ]));

            var brokenProtected = CBORValue.FromBytes([ 0xff ]);

            ExpectCodecFailure(() => COSESign1.   Parse(CBORValue.FromArray(brokenProtected, headers, CBORValue.Null, empty)));
            ExpectCodecFailure(() => COSEMac0.    Parse(CBORValue.FromArray(brokenProtected, headers, CBORValue.Null, empty)));
            ExpectCodecFailure(() => COSEEncrypt0.Parse(CBORValue.FromArray(brokenProtected, headers, CBORValue.Null)));

            // Nested: a signature, a recipient.
            ExpectCodecFailure(() => COSESign.   Parse(CBORValue.FromArray(empty, headers, CBORValue.Null, CBORValue.FromArray(CBORValue.FromArray(brokenProtected, headers, empty)))));
            ExpectCodecFailure(() => COSEEncrypt.Parse(CBORValue.FromArray(empty, headers, CBORValue.Null, CBORValue.FromArray(CBORValue.FromArray(brokenProtected, headers, empty)))));

            // A text string the codec cannot write as UTF-8.
            var unwritable = new COSEHeaders((CBORValue.FromInt64(42), CBORValue.FromText("\uD800")));

            ExpectCodecFailure(() => unwritable.ToProtectedByteArray());

        }

        #endregion

        #region Malformed_COSE_structures_are_told_apart_from_raw_codec_errors()

        [Test]
        public void Malformed_COSE_structures_are_told_apart_from_raw_codec_errors()
        {

            var structural = Assert.Throws<COSEException>(() => COSESign1.Parse([ 0x01 ]))!;

            Assert.That(structural.InnerException,  Is.Null);

            Assert.Throws<CBORException>(() => CBORValue.Parse(malformed));

        }

        #endregion

    }

}
