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
    /// Signer policies over a COSE_Sign message with several independent
    /// signers: every pair reported, all expected signers required, or a
    /// quorum of distinct ones, within a budget of signature and key pairs.
    /// The API and the tests follow Vanaheimr COSE 0.17.0.
    /// </summary>
    [TestFixture]
    public class COSEMultiSignerTests
    {

        #region Data

        private static readonly Byte[]   content  = "This is the content.".ToUTF8Bytes();

        // Each party receives the previous party's bytes and supplies its own
        // external data. Only the detached payload is common to all three.
        private static readonly COSEKey  first    = PrivateScalar(COSECurve.P256, Convert.FromHexString("57C92077664146E876760C9520D054AA93C3AFB04E306705DB6090308507B4D3"), COSEAlgorithm.ESP256, "11".ToUTF8Bytes());
        private static readonly COSEKey  second   = COSEKey.From(new Ed25519PrivateKeyParameters(Convert.FromHexString("9D61B19DEFFD5A60BA844AF492EC2CC44449C5697B326919703BAC031CAE7F60"), 0), null, COSEAlgorithm.Ed25519);
        private static readonly COSEKey  third    = PrivateScalar(COSECurve.P384, Convert.FromHexString("6952487A0A16EACE6E9A69EFD062D7671D68D23FF68722326348827C3A94E2A1743A1DF8901B948412CCA26CA4372CED"), COSEAlgorithm.ESP384);

        private static readonly COSEKey[] keys    = [ first.ToPublicCOSEKey(), second.ToPublicCOSEKey(), third.ToPublicCOSEKey() ];
        private static readonly Byte[][]  aad     = [ [ 0x01 ], [ 0x02 ], [ 0x03 ] ];

        private static readonly COSESign one      = COSESign.Sign(content, first, aad[0], DetachPayload: true);
        private static readonly COSESign two      = COSESign.Parse(one.ToByteArray()).AddSignature(second, aad[1], content);
        private static readonly COSESign all      = COSESign.Parse(two.ToByteArray()).AddSignature(third,  aad[2], content);

        private static Byte[]? AADOf(COSESignature _, Int32 Index)
            => aad[Index];

        #endregion

        #region Helpers

        private static COSEKey PrivateScalar(COSECurve Curve, Byte[] D, COSEAlgorithm Algorithm, Byte[]? KeyIdentifier = null)

            => COSEKey.From(new ECPrivateKeyParameters("EC", new BigInteger(1, D), Curve.DomainParameters!),
                            KeyIdentifier,
                            Algorithm);

        private static COSEKey Restricted(COSEKey Key, params COSEKeyOperation[] Operations)

            => COSEKey.Parse(CBORValue.FromMap([
                   .. Key.ToCBOR().AsMap().Where(static entry => entry.Key != CBORValue.FromInt64(4)),
                   new KeyValuePair<CBORValue, CBORValue>(CBORValue.FromInt64(4),
                                                          CBORValue.FromArray(Operations.Select(static operation => CBORValue.FromInt64((Int64) operation))))
               ]));

        private static COSESign DamagedMiddle()
        {

            var signatures  = all.Signatures.ToArray();
            var middle      = signatures[1];
            var bytes       = middle.Signature.ToArray();

            bytes[0] ^= 1;
            signatures[1] = new COSESignature(middle.ProtectedHeaderBytes, middle.UnprotectedHeader, bytes);

            return new COSESign(all.ProtectedHeaderBytes, all.UnprotectedHeader, all.Payload, signatures);

        }

        private static Boolean[] VerifyEach(COSESign Message, Byte[]? DetachedPayload, Byte[][] ExternalData)

            => Message.Signatures.Select((signature, index) => Message.Verify(signature, keys[index], out _, ExternalData[index], DetachedPayload)).ToArray();

        #endregion


        #region Each_handover_keeps_the_detached_payload_slot_and_every_earlier_signature()

        [Test]
        public void Each_handover_keeps_the_detached_payload_slot_and_every_earlier_signature()
        {

            var message = COSESign.Parse(all.ToByteArray());

            Assert.That(message.IsDetached,                                                       Is.True);
            Assert.That(message.Signatures.Select(signature => signature.Algorithm?.Name),         Is.EqualTo(new[] { "ESP256", "Ed25519", "ESP384" }));
            Assert.That(message.Signatures[0].ToCBOR().ToByteArray(),                              Is.EqualTo(one.Signatures[0].ToCBOR().ToByteArray()));
            Assert.That(message.Signatures[1].ToCBOR().ToByteArray(),                              Is.EqualTo(two.Signatures[1].ToCBOR().ToByteArray()));
            Assert.That(VerifyEach(message, content, aad),                                         Is.EqualTo(new[] { true, true, true }));

        }

        #endregion

        #region Every_signer_and_verifier_needs_the_common_payload_and_its_own_external_data()

        [Test]
        public void Every_signer_and_verifier_needs_the_common_payload_and_its_own_external_data()
        {

            Assert.Throws<COSEException>(() => one.AddSignature(second));

            Assert.That(VerifyEach(all, null,          aad),                        Is.EqualTo(new[] { false, false, false }));
            Assert.That(VerifyEach(all, content[1..],  aad),                        Is.EqualTo(new[] { false, false, false }));
            Assert.That(VerifyEach(all, content,       [ aad[0], aad[2], aad[1] ]), Is.EqualTo(new[] { true,  false, false }));

            Assert.That(all.TryVerifyAny(keys[1], out _, out _, DetachedPayload: content),  Is.False);

        }

        #endregion

        #region A_damaged_middle_signature_is_skipped_and_the_last_signer_still_found()

        [Test]
        public void A_damaged_middle_signature_is_skipped_and_the_last_signer_still_found()
        {

            var message = DamagedMiddle();

            Assert.That(VerifyEach(message, content, aad),                                                    Is.EqualTo(new[] { true, false, true }));
            Assert.That(message.TryVerifyAny(keys[1], out _,             out _, aad[1], content),             Is.False);
            Assert.That(message.TryVerifyAny(keys[2], out var signature, out var errorResponse, aad[2], content),  Is.True, errorResponse);
            Assert.That(signature,                                                                            Is.SameAs(message.Signatures[2]));

        }

        #endregion

        #region The_right_signer_is_found_even_with_the_same_algorithm_and_key_identifier()

        [Test]
        public void The_right_signer_is_found_even_with_the_same_algorithm_and_key_identifier()
        {

            var peer     = PrivateScalar(COSECurve.P256, Enumerable.Repeat((Byte) 1, 32).ToArray(), first.Algorithm!.Value, first.KeyIdentifier);
            var message  = COSESign.Parse(COSESign.Sign(content, first).AddSignature(peer).ToByteArray());

            Assert.That(message.VerifyAll([ peer.ToPublicCOSEKey(), first.ToPublicCOSEKey() ], out var errorResponse),  Is.True, errorResponse);
            Assert.That(message.Signatures.Select(signature => signature.KeyIdentifier),                                 Is.EqualTo(new[] { first.KeyIdentifier, first.KeyIdentifier }));
            Assert.That(message.Verify(message.Signatures[0], peer.ToPublicCOSEKey(), out _),                            Is.False);

            Assert.That(message.TryVerifyAny(peer. ToPublicCOSEKey(), out var signature, out _),  Is.True);
            Assert.That(signature,                                                                Is.SameAs(message.Signatures[1]));
            Assert.That(message.TryVerifyAny(first.ToPublicCOSEKey(), out signature,     out _),  Is.True);
            Assert.That(signature,                                                                Is.SameAs(message.Signatures[0]));

        }

        #endregion


        #region Every_pair_is_reported_in_wire_and_key_order_including_failures_and_aliases()

        [Test]
        public void Every_pair_is_reported_in_wire_and_key_order_including_failures_and_aliases()
        {

            var candidates  = new[] { keys[2], keys[0], keys[1], first };
            var damaged     = DamagedMiddle();
            var rows        = damaged.VerifySignatures(candidates, ExternalAADForSignature: AADOf, DetachedPayload: content);

            Assert.That(rows.Select(row => row.SignatureIndex),  Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(rows.Select(row => row.Results.Select(result => result.Verified).ToArray()),
                        Is.EqualTo(new[] {
                            new[] { false, true,  false, true  },
                            new[] { false, false, false, false },
                            new[] { true,  false, false, false }
                        }));

            foreach (var row in rows)
            {
                for (var keyIndex = 0; keyIndex < candidates.Length; keyIndex++)
                {

                    var expected = damaged.Verify(damaged.Signatures[row.SignatureIndex], candidates[keyIndex], out var errorResponse, aad[row.SignatureIndex], content);

                    Assert.That(row.Results[keyIndex],  Is.EqualTo(new COSEKeyVerification(keyIndex, expected, expected ? null : errorResponse)));

                }
            }

            var empty = one.VerifySignatures([]);

            Assert.That(empty,                    Has.Count.EqualTo(1));
            Assert.That(empty[0].Results,         Is.Empty);

        }

        #endregion

        #region Missing_content_is_reported_for_every_key()

        [Test]
        public void Missing_content_is_reported_for_every_key()
        {

            foreach (var result in one.VerifySignatures(keys)[0].Results)
            {
                Assert.That(result.Verified,       Is.False);
                Assert.That(result.ErrorResponse,  Does.Contain("detached"));
            }

        }

        #endregion

        #region The_verification_budget_is_checked_before_external_data_is_resolved()

        [Test]
        public void The_verification_budget_is_checked_before_external_data_is_resolved()
        {

            static Byte[]? Throwing(COSESignature _, Int32 __)
                => throw new InvalidOperationException("called");

            Assert.Throws<COSEException>(() => all.VerifySignatures(keys, ExternalAADForSignature: Throwing, MaxVerificationPairs: 8));

            Assert.That(all.VerifyAll      (keys,    out var errorResponse, ExternalAADForSignature: Throwing, MaxVerificationPairs: 8),  Is.False);
            Assert.That(errorResponse,                                                                                                     Does.Contain("MaxVerificationPairs"));
            Assert.That(all.VerifyThreshold(keys, 1, out errorResponse,     ExternalAADForSignature: Throwing, MaxVerificationPairs: 8),  Is.False);

            Assert.That(all.VerifyAll(keys, out errorResponse, ExternalAADForSignature: AADOf, DetachedPayload: content, MaxVerificationPairs: 9),  Is.True, errorResponse);

            Assert.Throws<COSEException>(() => all.VerifySignatures(keys, MaxVerificationPairs: -1));

        }

        #endregion

        #region The_complete_expected_signer_set_is_required_in_any_order()

        [Test]
        public void The_complete_expected_signer_set_is_required_in_any_order()
        {

            var message = COSESign.Parse(all.ToByteArray());

            Boolean VerifyAll(COSESign Message, IReadOnlyList<COSEKey> Keys)
                => Message.VerifyAll(Keys, out _, ExternalAADForSignature: AADOf, DetachedPayload: content);

            Assert.That(VerifyAll(message, keys.Reverse().ToArray()),          Is.True);
            Assert.That(VerifyAll(message, keys[1..]),                         Is.False);
            Assert.That(VerifyAll(two,     keys),                              Is.False);
            Assert.That(VerifyAll(message, [ keys[0], keys[0], keys[2] ]),     Is.False);
            Assert.That(VerifyAll(message, []),                                Is.False);

        }

        #endregion

        #region A_quorum_is_told_apart_from_unanimous_approval()

        [Test]
        public void A_quorum_is_told_apart_from_unanimous_approval()
        {

            var damaged = DamagedMiddle();

            Assert.That(damaged.VerifyAll      (keys,    out _,                  ExternalAADForSignature: AADOf, DetachedPayload: content),  Is.False);
            Assert.That(damaged.VerifyThreshold(keys, 2, out var errorResponse,  ExternalAADForSignature: AADOf, DetachedPayload: content),  Is.True, errorResponse);
            Assert.That(damaged.VerifyThreshold(keys, 3, out errorResponse,      ExternalAADForSignature: AADOf, DetachedPayload: content),  Is.False);
            Assert.That(errorResponse,                                                                                                       Does.Contain("2 distinct signers"));

            Assert.That(two.VerifyThreshold(keys,      2, out errorResponse, ExternalAADForSignature: AADOf, DetachedPayload: content),  Is.True, errorResponse);
            Assert.That(all.VerifyThreshold(keys[1..], 2, out errorResponse, ExternalAADForSignature: (_, index) => aad[index], DetachedPayload: content),  Is.True, errorResponse);

        }

        #endregion

        #region Invalid_thresholds_are_refused()

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(4)]
        public void Invalid_thresholds_are_refused(Int32 Threshold)
        {
            Assert.That(all.VerifyThreshold(keys, Threshold, out _, ExternalAADForSignature: AADOf, DetachedPayload: content),  Is.False);
        }

        #endregion

        #region Detached_content_shared_or_per_signature_data_and_the_algorithm_policy_apply()

        [Test]
        public void Detached_content_shared_or_per_signature_data_and_the_algorithm_policy_apply()
        {

            Assert.That(all.VerifyThreshold(keys, 1, out _),                                                                                  Is.False);
            Assert.That(all.VerifyAll      (keys,    out _, ExternalAADForSignature: AADOf, DetachedPayload: content[1..]),                  Is.False);
            Assert.That(all.VerifyThreshold(keys, 1, out var errorResponse, aad[1], DetachedPayload: content),                                Is.True, errorResponse);
            Assert.That(all.VerifyThreshold(keys, 2, out _, aad[1], DetachedPayload: content),                                                Is.False);
            Assert.That(all.VerifyThreshold(keys, 2, out _, ExternalAADForSignature: AADOf, DetachedPayload: content, ExpectedAlgorithm: first.Algorithm),  Is.False);

        }

        #endregion

        #region Neither_repeated_signature_bytes_nor_a_second_signature_by_the_same_key_count()

        [Test]
        public void Neither_repeated_signature_bytes_nor_a_second_signature_by_the_same_key_count()
        {

            var repeated = new COSESign(one.ProtectedHeaderBytes, one.UnprotectedHeader, null, [ one.Signatures[0], one.Signatures[0] ]);

            Assert.That(repeated.VerifyThreshold(keys, 2, out _, ExternalAADForSignature: AADOf, DetachedPayload: content),  Is.False);

            var alias  = PrivateScalar(COSECurve.P256, Convert.FromHexString("57C92077664146E876760C9520D054AA93C3AFB04E306705DB6090308507B4D3"), first.Algorithm!.Value, [ 0x12, 0x34 ]);
            var twice  = one.AddSignature(alias, aad[1], content);

            Assert.That(twice.Signatures[0].Signature,  Is.Not.EqualTo(twice.Signatures[1].Signature));

            Assert.That(twice.VerifyThreshold([ first, alias.ToPublicCOSEKey() ], 2, out _, ExternalAADForSignature: AADOf, DetachedPayload: content),  Is.False);
            Assert.That(twice.VerifyAll      ([ first, alias ],                      out _, ExternalAADForSignature: AADOf, DetachedPayload: content),  Is.False);
            Assert.That(twice.VerifyThreshold([ .. keys, alias ],                 2, out _, ExternalAADForSignature: AADOf, DetachedPayload: content),  Is.False);

        }

        #endregion

        #region Key_operations_are_checked_on_each_alias_and_symmetric_keys_ignored()

        [Test]
        public void Key_operations_are_checked_on_each_alias_and_symmetric_keys_ignored()
        {

            var restricted  = Restricted(first.ToPublicCOSEKey(), COSEKeyOperation.Sign);
            var symmetric   = COSEKey.FromSymmetricKey(new Byte[16]);

            Assert.That(one.VerifyThreshold([ symmetric,  restricted ], 1, out _,                 ExternalAADForSignature: AADOf, DetachedPayload: content),  Is.False);
            Assert.That(one.VerifyThreshold([ restricted, first      ], 1, out var errorResponse, ExternalAADForSignature: AADOf, DetachedPayload: content),  Is.True, errorResponse);

        }

        #endregion

        #region Signing_with_a_COSE_key_keeps_to_its_key_operations()

        [Test]
        public void Signing_with_a_COSE_key_keeps_to_its_key_operations()
        {

            var verifier = Restricted(first, COSEKeyOperation.Verify);

            Assert.That(Assert.Throws<COSEException>(() => COSESign.Sign(content, verifier))!.         Message,  Does.Contain("key_ops"));
            Assert.That(Assert.Throws<COSEException>(() => all.AddSignature(verifier, null, content))!.Message,  Does.Contain("key_ops"));

            var signed = COSESign.Sign(content, Restricted(first, COSEKeyOperation.Sign));

            Assert.That(signed.TryVerifyAny(Restricted(first.ToPublicCOSEKey(), COSEKeyOperation.Sign),   out _, out _),                  Is.False);
            Assert.That(signed.TryVerifyAny(Restricted(first.ToPublicCOSEKey(), COSEKeyOperation.Verify), out _, out var errorResponse),  Is.True, errorResponse);

        }

        #endregion

    }

}
