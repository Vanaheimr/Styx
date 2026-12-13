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
    /// A COSE message, header bucket, key or certificate hash owns its bytes:
    /// Neither the caller's input nor a returned array or CBOR tree can change
    /// it afterwards, and its lists are read-only. The tests follow Vanaheimr
    /// COSE 0.17.0 tests/immutability.test.ts.
    /// </summary>
    [TestFixture]
    public class COSEOwnershipTests
    {

        #region Data

        private static readonly Byte[]   content  = "This is the content.".ToUTF8Bytes();
        private static readonly Byte[]   d        = Convert.FromHexString("57C92077664146E876760C9520D054AA93C3AFB04E306705DB6090308507B4D3");

        private static COSEKey Signer(Byte[] D, Byte[]? KeyIdentifier = null)

            => COSEKey.From(new ECPrivateKeyParameters("EC", new BigInteger(1, D), COSECurve.P256.DomainParameters!),
                            KeyIdentifier,
                            COSEAlgorithm.ESP256);

        private static readonly COSEKey  key      = Signer(d, "11".ToUTF8Bytes());

        #endregion

        #region Helpers

        private static void Zero(Byte[]? Bytes)
            => Array.Clear(Bytes ?? []);

        private static void ZeroAll(CBORValue Value)
        {
            switch (Value.Kind)
            {

                case CBORValueKind.ByteString:
                    Zero(Value.AsBytes());
                    break;

                case CBORValueKind.Array:
                    foreach (var item in Value.AsArray())
                        ZeroAll(item);
                    break;

                case CBORValueKind.Map:
                    foreach (var entry in Value.AsMap())
                    {
                        ZeroAll(entry.Key);
                        ZeroAll(entry.Value);
                    }
                    break;

                case CBORValueKind.Tagged:
                    ZeroAll(Value.UntaggedValue);
                    break;

            }
        }

        private static Boolean IsReadOnly<T>(IReadOnlyList<T> List)
            => List is ICollection<T> { IsReadOnly: true };

        #endregion


        #region Input_views_exported_key_material_and_key_identifiers_are_isolated()

        [Test]
        public void Input_views_exported_key_material_and_key_identifiers_are_isolated()
        {

            var scalar  = d.ToArray();
            var kid     = new Byte[] { 0x03, 0x04 };
            var owned   = Signer(scalar, kid);
            var bytes   = owned.ToByteArray();

            Zero(scalar);
            Zero(kid);
            Zero(owned.KeyIdentifier);
            Zero(owned.D);
            Zero(owned.X);
            Zero(owned.Y);

            Assert.That(owned.ToByteArray(),  Is.EqualTo(bytes));
            Assert.That(owned.X,              Is.EqualTo(key.X));

            var symmetric  = new Byte[16];
            symmetric[0]   = 0x05;
            var secret     = COSEKey.FromSymmetricKey(symmetric, null, COSEAlgorithm.A128GCM);
            Zero(symmetric);
            Zero(secret.K);
            Assert.That(secret.K![0],         Is.EqualTo(0x05));

        }

        #endregion

        #region Nested_CBOR_values_shared_by_headers_and_key_extensions_are_isolated()

        [Test]
        public void Nested_CBOR_values_shared_by_headers_and_key_extensions_are_isolated()
        {

            var bytes    = new Byte[] { 1, 2, 3 };
            var label    = CBORValue.FromInt64(1001);
            var nested   = CBORValue.Tagged(new CBORTag(42), CBORValue.FromMap([ new (label, CBORValue.FromArray(CBORValue.FromBytes(bytes))) ]));
            var headers  = new COSEHeaders((label, nested));
            var owned    = COSEKey.Parse(CBORValue.FromMap([
                               new (CBORValue.FromInt64(1),  CBORValue.FromInt64(4)),
                               new (CBORValue.FromInt64(-1), CBORValue.FromBytes(bytes)),
                               new (label,                   nested)
                           ]));

            var protectedBytes  = headers.ToProtectedByteArray();
            var keyBytes        = owned.ToByteArray();

            Zero(bytes);
            Assert.That(headers.TryGet(label, out var fromHeaders),  Is.True);
            ZeroAll(fromHeaders);
            ZeroAll(owned.AdditionalParameters[0].Value);
            ZeroAll(headers.ToCBOR());
            ZeroAll(owned.ToCBOR());
            foreach (var parameter in headers)
                ZeroAll(parameter.Value);

            Assert.That(headers.ToProtectedByteArray(),       Is.EqualTo(protectedBytes));
            Assert.That(owned.ToByteArray(),                  Is.EqualTo(keyBytes));
            Assert.That(IsReadOnly(headers.Parameters),       Is.True);
            Assert.That(IsReadOnly(owned.AdditionalParameters), Is.True);

        }

        #endregion

        #region Parsed_and_constructed_Sign1_bytes_stay_consistent_with_verification()

        [Test]
        public void Parsed_and_constructed_Sign1_bytes_stay_consistent_with_verification()
        {

            var signed     = COSESign1.Sign(content, key);
            var expected   = signed.ToByteArray();
            var wire       = signed.ToByteArray();
            var parsed     = COSESign1.Parse(wire);
            var header     = signed.ProtectedHeaderBytes;
            var payload    = signed.Payload!;
            var signature  = signed.Signature;
            var built      = new COSESign1(header, signed.UnprotectedHeader, payload, signature);

            foreach (var array in new[] { wire, header, payload, signature })
                Zero(array);

            foreach (var message in new[] { parsed, built })
            {

                Zero(message.ProtectedHeaderBytes);
                Zero(message.Payload);
                Zero(message.Signature);
                Zero(message.KeyIdentifier);

                Assert.That(message.ToByteArray(),                             Is.EqualTo(expected));
                Assert.That(message.Verify(key.ToPublicCOSEKey(), out var errorResponse),  Is.True, errorResponse);

            }

        }

        #endregion

        #region Bodies_parsed_from_bytes_or_from_a_CBOR_tree_are_owned()

        [Test]
        public void Bodies_parsed_from_bytes_or_from_a_CBOR_tree_are_owned()
        {

            var original   = COSESign1.Sign(content, key).ToByteArray();
            var wire       = new Byte[original.Length + 2];
            original.CopyTo(wire, 1);
            var value      = CBORValue.Parse(original);
            var fromBytes  = COSESign1.Parse(wire.AsSpan(1, original.Length));
            var fromValue  = COSESign1.Parse(value);

            Zero(wire);
            ZeroAll(value);

            Assert.That(fromBytes.ToByteArray(),  Is.EqualTo(original));
            Assert.That(fromValue.ToByteArray(),  Is.EqualTo(original));

        }

        #endregion

        #region The_original_signer_list_and_signature_bytes_are_kept()

        [Test]
        public void The_original_signer_list_and_signature_bytes_are_kept()
        {

            var signed      = COSESign.Sign(content, key);
            var signatures  = signed.Signatures.ToList();
            var copy        = new COSESign(signed.ProtectedHeaderBytes, null, signed.Payload, signatures);

            signatures.Clear();
            Zero(copy.Signatures[0].Signature);
            Zero(copy.Signatures[0].ProtectedHeaderBytes);

            Assert.That(IsReadOnly(copy.Signatures),  Is.True);
            Assert.That(copy.Signatures is COSESignature[],  Is.False);
            Assert.That(copy.ToByteArray(),           Is.EqualTo(signed.ToByteArray()));
            Assert.That(copy.VerifyAll([ key.ToPublicCOSEKey() ], out var errorResponse),  Is.True, errorResponse);

        }

        #endregion

        #region Ciphertext_IVs_recipients_and_the_shared_key_are_protected()

        [Test]
        public void Ciphertext_IVs_recipients_and_the_shared_key_are_protected()
        {

            var secret      = Enumerable.Repeat((Byte) 5, 16).ToArray();
            var shared      = COSEKey.FromSymmetricKey(secret, null, COSEAlgorithm.A128GCM);
            var iv          = Enumerable.Repeat((Byte) 6, 12).ToArray();
            var recipients  = new List<COSERecipient> { COSERecipient.Direct(shared) };
            var encrypted   = COSEEncrypt. Encrypt(content, shared, recipients, iv);
            var single      = COSEEncrypt0.Encrypt(content, shared, Enumerable.Repeat((Byte) 7, 12).ToArray());

            Zero(secret);
            Zero(iv);
            recipients.Clear();
            Zero(shared.K);

            Assert.That(IsReadOnly(encrypted.Recipients),  Is.True);
            Assert.That(encrypted.Recipients,              Has.Count.EqualTo(1));

            Zero(single.   Ciphertext);
            Zero(single.   ProtectedHeaderBytes);
            Zero(encrypted.Ciphertext);
            Zero(encrypted.ProtectedHeaderBytes);
            Zero(encrypted.IV);

            Assert.That(single.   Decrypt(shared, out var one, out var errorOne),  Is.True, errorOne);
            Assert.That(one,  Is.EqualTo(content));
            Assert.That(encrypted.Decrypt(shared, out var two, out var errorTwo),  Is.True, errorTwo);
            Assert.That(two,  Is.EqualTo(content));

            var wrapped    = new Byte[] { 7, 8 };
            var recipient  = new COSERecipient([], null, wrapped);
            Zero(wrapped);
            Zero(recipient.Ciphertext);
            Assert.That(recipient.Ciphertext,  Is.EqualTo(new Byte[] { 7, 8 }));

        }

        #endregion

        #region MAC_tags_and_payloads_stay_intact()

        [Test]
        public void MAC_tags_and_payloads_stay_intact()
        {

            var macKey  = COSEKey.FromSymmetricKey(Enumerable.Repeat((Byte) 5, 32).ToArray(), null, COSEAlgorithm.HMAC256_256);

            var mac0    = COSEMac0.Create(content, macKey);
            Zero(mac0.Tag);
            Zero(mac0.Payload);
            Assert.That(mac0.Verify(macKey, out var error0),  Is.True, error0);

            var mac     = COSEMac.Create(content, macKey, [ COSERecipient.Direct(macKey) ]);
            Zero(mac.Tag);
            Zero(mac.Payload);
            Assert.That(mac.Verify(macKey, out var error),    Is.True, error);
            Assert.That(IsReadOnly(mac.Recipients),           Is.True);

        }

        #endregion

        #region Internal_buffers_stay_out_of_every_public_CBOR_tree()

        [Test]
        public void Internal_buffers_stay_out_of_every_public_CBOR_tree()
        {

            var aes  = COSEKey.FromSymmetricKey(Enumerable.Repeat((Byte) 5, 16).ToArray(), null, COSEAlgorithm.A128GCM);
            var hmac = COSEKey.FromSymmetricKey(Enumerable.Repeat((Byte) 7, 32).ToArray(), null, COSEAlgorithm.HMAC256_256);

            var sign      = COSESign.    Sign   (content, key);
            var sign1     = COSESign1.   Sign   (content, key);
            var encrypt0  = COSEEncrypt0.Encrypt(content, aes,  new Byte[12]);
            var encrypt   = COSEEncrypt. Encrypt(content, aes,  [ COSERecipient.Direct(aes)  ], Enumerable.Repeat((Byte) 1, 12).ToArray());
            var mac0      = COSEMac0.    Create (content, hmac);
            var mac       = COSEMac.     Create (content, hmac, [ COSERecipient.Direct(hmac) ]);

            var messages  = new (Func<CBORValue> ToCBOR, Func<Byte[]> ToBytes)[] {
                                (sign.    ToCBOR, () => sign.    ToByteArray()),
                                (sign1.   ToCBOR, () => sign1.   ToByteArray()),
                                (encrypt0.ToCBOR, () => encrypt0.ToByteArray()),
                                (encrypt. ToCBOR, () => encrypt. ToByteArray()),
                                (mac0.    ToCBOR, () => mac0.    ToByteArray()),
                                (mac.     ToCBOR, () => mac.     ToByteArray()),
                                (key.     ToCBOR, () => key.     ToByteArray())
                            };

            foreach (var (toCBOR, toBytes) in messages)
            {
                var original = toBytes();
                ZeroAll(toCBOR());
                Assert.That(toBytes(),  Is.EqualTo(original));
            }

        }

        #endregion

        #region The_certificate_thumbprint_is_isolated()

        [Test]
        public void The_certificate_thumbprint_is_isolated()
        {

            var digest  = Enumerable.Range(0, 32).Select(static i => (Byte) i).ToArray();
            var hash    = new COSECertificateHash(COSEAlgorithm.SHA256, digest);

            Zero(digest);
            Zero(hash.Value);

            Assert.That(hash.Value,  Is.EqualTo(Enumerable.Range(0, 32).Select(static i => (Byte) i).ToArray()));

        }

        #endregion

    }

}
