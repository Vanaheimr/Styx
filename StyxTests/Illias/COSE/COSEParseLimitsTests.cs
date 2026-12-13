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

using Org.BouncyCastle.Math;
using Org.BouncyCastle.Crypto.Parameters;

using org.GraphDefined.Vanaheimr.Illias;

#endregion

namespace org.GraphDefined.Vanaheimr.Illias.Tests
{

    /// <summary>
    /// The per-message resource limits of the COSE parsers, with the
    /// defaults of Vanaheimr COSE 0.17.0. The tests follow its limits tests.
    /// </summary>
    [TestFixture]
    public class COSEParseLimitsTests
    {

        #region Data

        private static readonly Byte[]     payload  = "This is the content.".ToUTF8Bytes();

        private static readonly COSEKey    first    = PrivateScalar(7);
        private static readonly COSEKey    second   = PrivateScalar(8);

        private static readonly CBORValue  empty    = CBORValue.FromBytes([]);
        private static readonly CBORValue  headers  = CBORValue.FromMap([]);

        private static readonly COSESign1  single   = COSESign1.Sign(payload, first);
        private static readonly COSESign   multi    = COSESign.Sign(payload, first.ToPrivateKey(), COSEAlgorithm.ES256)
                                                              .AddSignature(second.ToPrivateKey(), COSEAlgorithm.ES256);

        #endregion

        #region Helpers

        private static COSEKey PrivateScalar(Byte Fill)

            => COSEKey.From(new ECPrivateKeyParameters("EC", new BigInteger(1, Enumerable.Repeat(Fill, 32).ToArray()), COSECurve.P256.DomainParameters!),
                            null,
                            COSEAlgorithm.ES256);

        private static CBORValue Array(params CBORValue[] Items)
            => CBORValue.FromArray(Items);

        private static CBORValue Map(params (Int64 Label, CBORValue Value)[] Entries)
            => CBORValue.FromMap(Entries.Select(static entry => new KeyValuePair<CBORValue, CBORValue>(CBORValue.FromInt64(entry.Label), entry.Value)));

        // Two branches with two leaves each: six recipients on two levels.
        private static CBORValue Recipients()
        {

            var recipient  = Array(empty, headers, empty);
            var branch     = Array(empty, headers, empty, Array(recipient, recipient));

            return Array(branch, branch);

        }

        #endregion


        #region The_wire_length_is_checked_before_decoding()

        [Test]
        public void The_wire_length_is_checked_before_decoding()
        {

            var limits  = new COSEParseLimits { MaxMessageBytes = 0 };
            var data    = new Byte[] { 0xff };

            Assert.That(COSESign1.   TryParse(data, out _, out var e1, limits),  Is.False);  Assert.That(e1, Does.Contain("message size"));
            Assert.That(COSESign.    TryParse(data, out _, out var e2, limits),  Is.False);  Assert.That(e2, Does.Contain("message size"));
            Assert.That(COSEMac0.    TryParse(data, out _, out var e3, limits),  Is.False);  Assert.That(e3, Does.Contain("message size"));
            Assert.That(COSEMac.     TryParse(data, out _, out var e4, limits),  Is.False);  Assert.That(e4, Does.Contain("message size"));
            Assert.That(COSEEncrypt0.TryParse(data, out _, out var e5, limits),  Is.False);  Assert.That(e5, Does.Contain("message size"));
            Assert.That(COSEEncrypt. TryParse(data, out _, out var e6, limits),  Is.False);  Assert.That(e6, Does.Contain("message size"));
            Assert.That(COSEKey.     TryParse(data, out _, out var e7, limits),  Is.False);  Assert.That(e7, Does.Contain("message size"));

        }

        #endregion

        #region The_exact_encoded_size_is_accepted_and_one_byte_less_refused_on_both_input_paths()

        [Test]
        public void The_exact_encoded_size_is_accepted_and_one_byte_less_refused_on_both_input_paths()
        {

            var bytes = single.ToByteArray();

            Assert.That(COSESign1.Parse(bytes, new COSEParseLimits { MaxMessageBytes = bytes.Length }).ToByteArray(),  Is.EqualTo(bytes));
            Assert.That(COSESign1.Parse(single.ToCBOR(), new COSEParseLimits { MaxMessageBytes = bytes.Length }).ToByteArray(),  Is.EqualTo(bytes));

            Assert.That(Assert.Throws<COSEException>(() => COSESign1.Parse(bytes,           new COSEParseLimits { MaxMessageBytes = bytes.Length - 1 }))!.Message,  Does.Contain("message size"));
            Assert.That(Assert.Throws<COSEException>(() => COSESign1.Parse(single.ToCBOR(), new COSEParseLimits { MaxMessageBytes = bytes.Length - 1 }))!.Message,  Does.Contain("message size"));

            foreach (var limits in new[] { new COSEParseLimits { MaxDepth = 1 }, new COSEParseLimits { MaxItems = 2 } })
            {
                Assert.Throws<COSEException>(() => COSESign1.Parse(bytes,           limits));
                Assert.Throws<COSEException>(() => COSESign1.Parse(single.ToCBOR(), limits));
            }

        }

        #endregion

        #region Depth_and_items_count_from_the_root_on_both_input_paths()

        [Test]
        public void Depth_and_items_count_from_the_root_on_both_input_paths()
        {

            // tag(18) > array > map > key 4 and its byte string: depth 3,
            // and tag, array, four elements, one key and one value: 8 items.
            var message = Array(empty, Map((4, CBORValue.FromBytes([ 1 ]))), CBORValue.FromBytes(payload), empty);
            var tagged  = CBORValue.Tagged(CBORTag.COSESign1, message);

            foreach (var input in new Func<COSEParseLimits, Boolean>[] {
                         limits => COSESign1.TryParse(tagged,                out _, out _, limits),
                         limits => COSESign1.TryParse(tagged.ToByteArray(),  out _, out _, limits)
                     })
            {
                Assert.That(input(new COSEParseLimits { MaxDepth = 3 }),  Is.True);
                Assert.That(input(new COSEParseLimits { MaxDepth = 2 }),  Is.False);
                Assert.That(input(new COSEParseLimits { MaxItems = 8 }),  Is.True);
                Assert.That(input(new COSEParseLimits { MaxItems = 7 }),  Is.False);
            }

        }

        #endregion

        #region Deeply_nested_supplied_input_is_refused_before_copying_or_re_encoding()

        [Test]
        public void Deeply_nested_supplied_input_is_refused_before_copying_or_re_encoding()
        {

            var nested = empty;

            for (var i = 0; i < 1000; i++)
                nested = Array(nested);

            Assert.That(COSESign.TryParse(nested, out _, out var errorResponse),  Is.False);
            Assert.That(errorResponse,                                            Does.Contain("nesting depth"));

            Assert.That(COSESign.TryParse(multi.ToCBOR(), out _, out errorResponse, new COSEParseLimits { MaxMessageBytes = 1 }),  Is.False);
            Assert.That(errorResponse,                                                                                          Does.Contain("message size"));

        }

        #endregion

        #region Signatures_are_counted_and_with_them_a_countersignature()

        [Test]
        public void Signatures_are_counted_and_with_them_a_countersignature()
        {

            foreach (var input in new Func<COSEParseLimits, (Boolean, COSESign?, String?)>[] {
                         limits => (COSESign.TryParse(multi.ToByteArray(), out var sign, out var error, limits), sign, error),
                         limits => (COSESign.TryParse(multi.ToCBOR(),      out var sign, out var error, limits), sign, error)
                     })
            {

                var (accepted, sign, _) = input(new COSEParseLimits { MaxSignatures = 2 });

                Assert.That(accepted,               Is.True);
                Assert.That(sign!.Signatures,       Has.Count.EqualTo(2));

                var (refused, _, error) = input(new COSEParseLimits { MaxSignatures = 1 });

                Assert.That(refused,                Is.False);
                Assert.That(error,                  Does.Contain("signature count"));

            }

            var countersigned = single.AddCountersignature(second.ToPrivateKey(), COSEAlgorithm.ES256).ToByteArray();

            Assert.That(COSESign1.TryParse(countersigned, out _,          out var errorResponse, new COSEParseLimits { MaxSignatures = 1 }),  Is.False);
            Assert.That(errorResponse,                                                                                                       Does.Contain("signature count"));
            Assert.That(COSESign1.TryParse(countersigned, out var parsed, out errorResponse,     new COSEParseLimits { MaxSignatures = 2 }),  Is.True, errorResponse);
            Assert.That(parsed!.Countersignatures,                                                                                           Has.Count.EqualTo(1));

            // One under label 7, an array of two under label 11: four in all.
            var counter  = Array(empty, headers, empty);
            var counted  = Array(empty, Map((7, counter), (11, Array(counter, counter))), empty, empty);

            Assert.That(COSESign1.TryParse(counted, out _,      out errorResponse, new COSEParseLimits { MaxSignatures = 3 }),  Is.False);
            Assert.That(errorResponse,                                                                                         Does.Contain("signature count"));
            Assert.That(COSESign1.TryParse(counted, out parsed, out errorResponse, new COSEParseLimits { MaxSignatures = 4 }),  Is.True, errorResponse);
            Assert.That(parsed!.Countersignatures,                                                                             Has.Count.EqualTo(2));

        }

        #endregion

        #region The_default_signature_bound_applies_before_any_signature_is_parsed()

        [Test]
        public void The_default_signature_bound_applies_before_any_signature_is_parsed()
        {

            var signatures  = Enumerable.Repeat(multi.Signatures[0].ToCBOR(), COSEParseLimits.Default.MaxSignatures + 1).ToArray();
            var input       = Array(empty, headers, empty, Array(signatures));

            Assert.That(COSESign.TryParse(input, out _,         out var errorResponse),  Is.False);
            Assert.That(errorResponse,                                                   Does.Contain("signature count"));

            Assert.That(COSESign.TryParse(input, out var parsed, out errorResponse, new COSEParseLimits { MaxSignatures = signatures.Length }),  Is.True, errorResponse);
            Assert.That(parsed!.Signatures,                                                                                                       Has.Count.EqualTo(signatures.Length));

        }

        #endregion

        #region The_recipient_count_is_shared_across_branches_and_the_depth_bounded_separately()

        [Test]
        public void The_recipient_count_is_shared_across_branches_and_the_depth_bounded_separately()
        {

            var encrypted  = Array(empty, headers, empty,        Recipients());
            var mac        = Array(empty, headers, empty, empty, Recipients());

            var parsers = new (CBORValue Message, Func<CBORValue, COSEParseLimits, (Boolean Accepted, IReadOnlyList<COSERecipient>? Recipients, String? Error)> Parse)[] {
                (encrypted, (value, limits) => (COSEEncrypt.TryParse(value,               out var message, out var error, limits), message?.Recipients, error)),
                (encrypted, (value, limits) => (COSEEncrypt.TryParse(value.ToByteArray(), out var message, out var error, limits), message?.Recipients, error)),
                (mac,       (value, limits) => (COSEMac.    TryParse(value,               out var message, out var error, limits), message?.Recipients, error)),
                (mac,       (value, limits) => (COSEMac.    TryParse(value.ToByteArray(), out var message, out var error, limits), message?.Recipients, error))
            };

            foreach (var (message, parser) in parsers)
            {

                Assert.That(parser(message, new COSEParseLimits { MaxRecipients     = 5 }).Error,  Does.Contain("recipient count"));
                Assert.That(parser(message, new COSEParseLimits { MaxRecipientDepth = 1 }).Error,  Does.Contain("recipient depth"));

                var (accepted, recipients, error) = parser(message, new COSEParseLimits { MaxRecipients = 6, MaxRecipientDepth = 2 });

                Assert.That(accepted,                    Is.True, error);
                Assert.That(recipients,                  Has.Count.EqualTo(2));
                Assert.That(recipients![1].Recipients,   Has.Count.EqualTo(2));

            }

            var branch = Recipients().AsArray()[0];

            Assert.That(COSERecipient.TryParse(branch, out _,             out var errorResponse, new COSEParseLimits { MaxRecipients = 2 }),  Is.False);
            Assert.That(errorResponse,                                                                                                       Does.Contain("recipient count"));
            Assert.That(COSERecipient.TryParse(branch, out var recipient, out errorResponse,     new COSEParseLimits { MaxRecipients = 3 }),  Is.True, errorResponse);
            Assert.That(recipient!.Recipients,                                                                                               Has.Count.EqualTo(2));

        }

        #endregion

        #region Invalid_limits_are_refused_without_changing_the_defaults()

        [Test]
        public void Invalid_limits_are_refused_without_changing_the_defaults()
        {

            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new COSEParseLimits { MaxSignatures    = -1 });
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new COSEParseLimits { MaxMessageBytes  = -1 });
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = new COSEParseLimits { MaxDepth         = 65 });

            Assert.That(COSESign.Parse(multi.ToByteArray()).Signatures,  Has.Count.EqualTo(2));

            Assert.That(COSEParseLimits.Default.MaxMessageBytes,    Is.EqualTo(32 * 1024 * 1024));
            Assert.That(COSEParseLimits.Default.MaxDepth,           Is.EqualTo(64));
            Assert.That(COSEParseLimits.Default.MaxItems,           Is.EqualTo(65_536));
            Assert.That(COSEParseLimits.Default.MaxSignatures,      Is.EqualTo(64));
            Assert.That(COSEParseLimits.Default.MaxRecipients,      Is.EqualTo(128));
            Assert.That(COSEParseLimits.Default.MaxRecipientDepth,  Is.EqualTo(8));

        }

        #endregion

        #region The_CBOR_reader_counts_items_when_asked()

        [Test]
        public void The_CBOR_reader_counts_items_when_asked()
        {

            // tag, array, three elements: five items.
            var data = CBORValue.Tagged(CBORTag.COSESign1, Array(empty, empty, empty)).ToByteArray();

            Assert.That(CBORValue.TryParse(data, out _, out _,                 new CBORReaderOptions { MaxItems = 5 }),  Is.True);
            Assert.That(CBORValue.TryParse(data, out _, out var errorResponse, new CBORReaderOptions { MaxItems = 4 }),  Is.False);
            Assert.That(errorResponse,                                                                                    Does.Contain("data items"));
            Assert.That(CBORValue.TryParse(data, out _, out _),                                                           Is.True);

        }

        #endregion

    }

}
