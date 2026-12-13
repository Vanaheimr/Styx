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
    /// What a COSE key restricts itself to [RFC 9052, Section 7.1]: its
    /// key_ops and its alg, enforced for every operation; a key map with a
    /// label given twice, and a message whose alg headers contradict the
    /// algorithm in use, are refused. These are the rules of Vanaheimr COSE
    /// 0.17.0, and the tests follow its key-usage tests.
    /// </summary>
    [TestFixture]
    public class COSEKeyUsageTests
    {

        #region Data

        private static readonly Byte[]  payload  = "This is the content.".ToUTF8Bytes();
        private static readonly Byte[]  secret   = Enumerable.Repeat((Byte) 42, 32).ToArray();

        private static readonly COSEKey mac      = COSEKey.FromSymmetricKey(secret, null, COSEAlgorithm.HMAC256_256);
        private static readonly COSEKey aes      = COSEKey.FromSymmetricKey(secret, null, COSEAlgorithm.A256GCM);
        private static readonly COSEKey kek      = COSEKey.FromSymmetricKey(Enumerable.Repeat((Byte) 9, 32).ToArray(), null, COSEAlgorithm.A256KW);

        private static readonly COSEKey es256    = PrivateScalar(COSECurve.P256, 7, COSEAlgorithm.ES256);

        #endregion

        #region Helpers

        private static COSEKey PrivateScalar(COSECurve Curve, Byte Fill, COSEAlgorithm Algorithm)

            => COSEKey.From(new ECPrivateKeyParameters("EC", new BigInteger(1, Enumerable.Repeat(Fill, 32).ToArray()), Curve.DomainParameters!),
                            null,
                            Algorithm);

        /// <summary>
        /// The same key bytes; only the permissions on the imported key change.
        /// </summary>
        private static COSEKey Restricted(COSEKey Key, params COSEKeyOperation[] Operations)

            => COSEKey.Parse(CBORValue.FromMap([
                   .. Key.ToCBOR().AsMap().Where(static entry => entry.Key != CBORValue.FromInt64(4)),
                   new KeyValuePair<CBORValue, CBORValue>(CBORValue.FromInt64(4),
                                                          CBORValue.FromArray(Operations.Select(static operation => CBORValue.FromInt64((Int64) operation))))
               ]));

        private static COSEKey WithAlgorithm(COSEKey Key, COSEAlgorithm Algorithm)

            => COSEKey.Parse(CBORValue.FromMap([
                   .. Key.ToCBOR().AsMap().Where(static entry => entry.Key != CBORValue.FromInt64(3)),
                   new KeyValuePair<CBORValue, CBORValue>(CBORValue.FromInt64(3), Algorithm.ToCBOR())
               ]));

        private static Byte[] IV(Byte Fill)
            => Enumerable.Repeat(Fill, 12).ToArray();

        #endregion


        #region Operation_labels_round_trip_without_changing_the_thumbprint()

        [Test]
        public void Operation_labels_round_trip_without_changing_the_thumbprint()
        {

            var key     = new COSEKey(COSEKeyType.Symmetric,
                                      K:              secret,
                                      KeyOperations:  [ CBORValue.FromInt64(3), CBORValue.FromInt64(4) ]);

            var parsed  = COSEKey.Parse(key.ToCBOR());

            Assert.That(parsed.AllowsOperation(COSEKeyOperation.Encrypt),  Is.True);
            Assert.That(parsed.AllowsOperation(COSEKeyOperation.Decrypt),  Is.True);
            Assert.That(parsed.AllowsOperation(COSEKeyOperation.WrapKey),  Is.False);
            Assert.That(parsed.Thumbprint(),                               Is.EqualTo(aes.Thumbprint()));

        }

        #endregion

        #region Ambiguous_or_malformed_restrictions_are_refused_and_unknown_operations_grant_nothing()

        [Test]
        public void Ambiguous_or_malformed_restrictions_are_refused_and_unknown_operations_grant_nothing()
        {

            KeyValuePair<CBORValue, CBORValue> Entry(Int64 Label, CBORValue Value)
                => new (CBORValue.FromInt64(Label), Value);

            var type      = Entry( 1, CBORValue.FromInt64(4));
            var material  = Entry(-1, CBORValue.FromBytes(secret));
            var ops       = Entry( 4, CBORValue.FromArray(CBORValue.FromInt64(1234), CBORValue.FromText("private")));

            Assert.That(COSEKey.TryParse(CBORValue.FromMap([type, material, ops, ops]),                                   out _, out _),  Is.False);
            Assert.That(COSEKey.TryParse(CBORValue.FromMap([type, material, type]),                                       out _, out _),  Is.False);
            Assert.That(COSEKey.TryParse(CBORValue.FromMap([type, material, Entry(4, CBORValue.FromArray(CBORValue.Null))]), out _, out _),  Is.False);
            Assert.That(COSEKey.Parse   (CBORValue.FromMap([type, material, ops])).AllowsOperation(COSEKeyOperation.Encrypt),            Is.False);

            // Only the public key of a key agreement may have empty key_ops.
            Assert.Throws<COSEException>(() => Restricted(aes));

        }

        #endregion

        #region Sign1_separates_signing_from_verification()

        [Test]
        public void Sign1_separates_signing_from_verification()
        {

            var signer    = Restricted(es256, COSEKeyOperation.Sign);
            var verifier  = Restricted(es256, COSEKeyOperation.Verify);
            var single    = COSESign1.Sign(payload, signer);

            Assert.That(single.Verify(verifier.ToPublicCOSEKey(), out var errorResponse),  Is.True, errorResponse);
            Assert.That(single.Verify(signer.  ToPublicCOSEKey(), out _),                  Is.False);

            Assert.That(Assert.Throws<COSEException>(() => COSESign1.Sign(payload, verifier))!.Message,  Does.Contain("key_ops"));

        }

        #endregion

        #region The_key_is_checked_even_when_caller_and_protected_header_agree()

        [Test]
        public void The_key_is_checked_even_when_caller_and_protected_header_agree()
        {

            var wrong = WithAlgorithm(es256, COSEAlgorithm.ESP256);

            Assert.That(COSESign1.Sign(payload, es256).Verify(wrong.ToPublicCOSEKey(), out _),                       Is.False);
            Assert.Throws<COSEException>(() => COSESign1.Sign(payload, WithAlgorithm(es256, COSEAlgorithm.ESP384)));
            Assert.Throws<COSEException>(() => COSESign1.Sign(payload, COSEKey.FromSymmetricKey(secret, null, COSEAlgorithm.ESP256)));

        }

        #endregion

        #region Conflicting_and_unsupported_algorithm_headers_are_refused_even_with_an_explicit_expectation()

        [Test]
        public void Conflicting_and_unsupported_algorithm_headers_are_refused_even_with_an_explicit_expectation()
        {

            var signed   = COSESign1.Sign(payload, es256);
            var headers  = COSEHeaders.Create(COSEAlgorithm.ESP256);
            var changed  = new COSESign1(signed.ProtectedHeaderBytes, headers, signed.Payload, signed.Signature);

            Assert.That(changed.Verify(es256.ToPublicKey(), out _, ExpectedAlgorithm: COSEAlgorithm.ES256),  Is.False);
            Assert.That(signed. Verify(es256.ToPublicKey(), out var errorResponse, ExpectedAlgorithm: COSEAlgorithm.ES256),  Is.True, errorResponse);

            Assert.Throws<COSEException>(() => COSESign1.Sign(payload, es256.ToPrivateKey(), signed.ProtectedHeader, headers));

            var unsupported = new COSEHeaders((COSEHeaderLabel.Algorithm, CBORValue.FromText("private")));

            Assert.Throws<COSEException>(() => COSEMac0.    Create (payload, mac, unsupported));
            Assert.Throws<COSEException>(() => COSEEncrypt0.Encrypt(payload, aes, unsupported, null, IV(0)));

        }

        #endregion

        #region Signature_permissions_hold_for_OKP_ML_DSA_and_composite_keys()

        [Test]
        public void Signature_permissions_hold_for_OKP_ML_DSA_and_composite_keys()
        {

            foreach (var key in new[] {
                         COSEKey.From(new Ed25519PrivateKeyParameters(secret, 0), null, COSEAlgorithm.Ed25519),
                         COSEKey.From(COSEKeyPair.NewMLDsa44().       Private, null, COSEAlgorithm.MLDsa44),
                         COSEKey.From(COSEKeyPair.NewMLDsa44Ed25519().Private, null, COSEAlgorithm.MLDsa44Ed25519)
                     })
            {

                var message = COSESign1.Sign(payload, Restricted(key, COSEKeyOperation.Sign));

                Assert.That(message.Verify(Restricted(key.ToPublicCOSEKey(), COSEKeyOperation.Verify), out var errorResponse),  Is.True, errorResponse);
                Assert.That(message.Verify(Restricted(key.ToPublicCOSEKey(), COSEKeyOperation.Sign),   out _),                  Is.False);
                Assert.That(Assert.Throws<COSEException>(() => COSESign1.Sign(payload, Restricted(key, COSEKeyOperation.Verify)))!.Message,
                            Does.Contain("key_ops"));

            }

        }

        #endregion

        #region Both_HMAC_directions_are_checked_and_a_different_tag_width_is_refused()

        [Test]
        public void Both_HMAC_directions_are_checked_and_a_different_tag_width_is_refused()
        {

            var create  = Restricted(mac, COSEKeyOperation.MacCreate);
            var verify  = Restricted(mac, COSEKeyOperation.MacVerify);
            var narrow  = WithAlgorithm(mac, COSEAlgorithm.HMAC256_64);

            Assert.That(Assert.Throws<COSEException>(() => COSEMac0.Create(payload, verify))!.                         Message,  Does.Contain("key_ops"));
            Assert.That(Assert.Throws<COSEException>(() => COSEMac. Create(payload, verify, [COSERecipient.Direct(mac)]))!.Message,  Does.Contain("key_ops"));

            var mac0 = COSEMac0.Create(payload, create);

            Assert.That(mac0.Verify(verify, out var errorResponse),                                        Is.True, errorResponse);
            Assert.That(mac0.Verify(create, out _),                                                        Is.False);
            Assert.That(mac0.Verify(narrow, out _, ExpectedAlgorithm: COSEAlgorithm.HMAC256_256),          Is.False);

            var multi = COSEMac.Create(payload, create, [COSERecipient.Direct(mac)]);

            Assert.That(multi.Verify(verify, out errorResponse),                                           Is.True, errorResponse);
            Assert.That(multi.Verify(create, out _),                                                       Is.False);
            Assert.That(multi.Verify(narrow, out _, ExpectedAlgorithm: COSEAlgorithm.HMAC256_256),         Is.False);

        }

        #endregion

        #region Content_key_restrictions_hold_on_Encrypt0_and_direct_recipients()

        [Test]
        public void Content_key_restrictions_hold_on_Encrypt0_and_direct_recipients()
        {

            var encrypt  = Restricted(aes, COSEKeyOperation.Encrypt);
            var decrypt  = Restricted(aes, COSEKeyOperation.Decrypt);

            Assert.That(Assert.Throws<COSEException>(() => COSEEncrypt0.Encrypt(payload, decrypt, IV(0)))!.                              Message,  Does.Contain("key_ops"));
            Assert.That(Assert.Throws<COSEException>(() => COSEEncrypt. Encrypt(payload, decrypt, [COSERecipient.Direct(aes)], IV(0)))!.Message,  Does.Contain("key_ops"));

            var single = COSEEncrypt0.Encrypt(payload, encrypt, IV(0));

            Assert.That(single.Decrypt(decrypt, out var plaintext, out var errorResponse),                         Is.True, errorResponse);
            Assert.That(plaintext,                                                                                 Is.EqualTo(payload));
            Assert.That(single.Decrypt(encrypt, out _, out _),                                                     Is.False);
            Assert.That(single.Decrypt(mac,     out _, out _, ExpectedAlgorithm: COSEAlgorithm.A256GCM),           Is.False);

            var multi = COSEEncrypt.Encrypt(payload, encrypt, [COSERecipient.Direct(aes)], IV(1));

            Assert.That(multi.Decrypt(decrypt, out plaintext, out errorResponse),                                  Is.True, errorResponse);
            Assert.That(multi.Decrypt(encrypt, out _, out _),                                                      Is.False);
            Assert.That(multi.Decrypt(mac,     out _, out _, ExpectedAlgorithm: COSEAlgorithm.A256GCM),            Is.False);

        }

        #endregion

        #region The_wrapping_key_is_checked_apart_from_the_content_key()

        [Test]
        public void The_wrapping_key_is_checked_apart_from_the_content_key()
        {

            var wrap       = Restricted(kek, COSEKeyOperation.WrapKey);
            var unwrap     = Restricted(kek, COSEKeyOperation.UnwrapKey);
            var recipient  = COSERecipient.KeyWrap(secret, wrap);

            Assert.That(Assert.Throws<COSEException>(() => COSERecipient.KeyWrap(secret, unwrap))!.Message,  Does.Contain("key_ops"));
            Assert.That(Assert.Throws<COSEException>(() => COSERecipient.KeyWrap(secret, mac))!.   Message,  Does.Contain("key names"));

            Assert.That(recipient.ContentKey(wrap),                                        Is.Null);
            Assert.That(recipient.ContentKey(WithAlgorithm(kek, COSEAlgorithm.A256GCM)),   Is.Null);
            Assert.That(recipient.ContentKey(unwrap),                                      Is.EqualTo(secret));

            Assert.That(COSEMac.Create(payload, mac, [recipient]).Verify(unwrap, out var errorResponse),  Is.True, errorResponse);

        }

        #endregion

        #region Decryption_continues_past_an_incompatible_direct_recipient_to_an_authorized_wrapping_key()

        [Test]
        public void Decryption_continues_past_an_incompatible_direct_recipient_to_an_authorized_wrapping_key()
        {

            var encrypted = COSEEncrypt.Encrypt(payload, aes, [ COSERecipient.Direct(aes), COSERecipient.KeyWrap(secret, kek) ], IV(2));

            Assert.That(COSEEncrypt.TryParse(encrypted.ToByteArray(), out var parsed, out var parseError),  Is.True, parseError);
            var message = parsed!;

            Assert.That(message.Decrypt(Restricted(kek, COSEKeyOperation.WrapKey),   out _,             out _),                  Is.False);
            Assert.That(message.Decrypt(Restricted(kek, COSEKeyOperation.UnwrapKey), out var plaintext, out var errorResponse),  Is.True, errorResponse);
            Assert.That(plaintext,                                                                                               Is.EqualTo(payload));
            Assert.That(message.Decrypt(Restricted(aes, COSEKeyOperation.Decrypt),   out _,             out errorResponse),      Is.True, errorResponse);

        }

        #endregion

        #region Both_permitted_AES_operation_pairs_are_honoured()

        [Test]
        public void Both_permitted_AES_operation_pairs_are_honoured()
        {

            var message = COSEEncrypt0.Encrypt(payload, Restricted(aes, COSEKeyOperation.WrapKey), IV(3));

            Assert.That(message.Decrypt(Restricted(aes, COSEKeyOperation.UnwrapKey), out _, out var errorResponse),  Is.True, errorResponse);

            var recipient = COSERecipient.KeyWrap(secret, Restricted(kek, COSEKeyOperation.Encrypt));

            Assert.That(recipient.ContentKey(Restricted(kek, COSEKeyOperation.Decrypt)),  Is.EqualTo(secret));

        }

        #endregion

        #region Algorithm_and_role_are_enforced_on_both_sides_of_ECDH()

        [Test]
        public void Algorithm_and_role_are_enforced_on_both_sides_of_ECDH()
        {

            static COSEKey Pair(Byte Fill)
                => PrivateScalar(COSECurve.P256, Fill, COSEAlgorithm.ECDH_ES_HKDF_256);

            var receiver  = Restricted(Pair(1), COSEKeyOperation.DeriveBits);
            var sender    = Restricted(Pair(2), COSEKeyOperation.DeriveKey);

            // The public half of a key that may only derive has empty key_ops.
            Assert.That(receiver.ToPublicCOSEKey().KeyOperations,  Is.Empty);

            var (recipient, contentKey) = COSERecipient.ECDHDirect(receiver.ToPublicCOSEKey(), sender, COSEAlgorithm.A128GCM);

            Assert.That(recipient.ContentKey(receiver, COSEAlgorithm.A128GCM),                                                   Is.EqualTo(contentKey.K));
            Assert.That(recipient.ContentKey(Restricted(Pair(1), COSEKeyOperation.Sign), COSEAlgorithm.A128GCM),                 Is.Null);
            Assert.That(recipient.ContentKey(WithAlgorithm(receiver, COSEAlgorithm.ECDH_ES_HKDF_512), COSEAlgorithm.A128GCM),    Is.Null);

            Assert.That(Assert.Throws<COSEException>(() => COSERecipient.ECDHDirect(Restricted(Pair(1), COSEKeyOperation.Verify).ToPublicCOSEKey(), sender, COSEAlgorithm.A128GCM))!.Message,
                        Does.Contain("key_ops"));
            Assert.That(Assert.Throws<COSEException>(() => COSERecipient.ECDHDirect(receiver.ToPublicCOSEKey(), Restricted(Pair(2), COSEKeyOperation.Sign), COSEAlgorithm.A128GCM))!.Message,
                        Does.Contain("key_ops"));
            Assert.That(Assert.Throws<COSEException>(() => COSERecipient.ECDHKeyWrap(secret, receiver.ToPublicCOSEKey(), sender, COSEAlgorithm.ECDH_ES_A128KW))!.Message,
                        Does.Contain("key names"));

        }

        #endregion

    }

}
