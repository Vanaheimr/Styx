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

using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Pkcs;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;

#endregion

namespace org.GraphDefined.Vanaheimr.Illias
{

    /// <summary>
    /// The composites of ML-DSA in X.509 [RFC 10073, Sections 5 and 7]: one
    /// object identifier for the key and the signature, its parameters
    /// absent; the public key the raw mldsaPK || tradPK in the BIT STRING;
    /// the signature the raw mldsaSig || tradSig; the private key in PKCS#8
    /// the raw mldsaSeed || tradSK in the OCTET STRING.
    ///
    /// Bouncy Castle knows none of it, so certificates, requests and keys of
    /// a composite go through here: a signature factory to issue with, a
    /// verifier provider to check with, and the encodings of the keys.
    /// </summary>
    public static class CompositeMLDsaX509
    {

        #region AlgorithmIdentifier(Composite)

        /// <summary>
        /// The algorithm identifier of a composite: its object identifier,
        /// the parameters absent [RFC 10073, Section 7].
        /// </summary>
        public static AlgorithmIdentifier AlgorithmIdentifier(CompositeMLDsaParameters Composite)
            => new (new DerObjectIdentifier(Composite.ObjectIdentifier));

        #endregion

        #region TryGetComposite(AlgorithmIdentifier)

        /// <summary>
        /// The composite an algorithm identifier names, if it names one this
        /// implementation knows - and names it as RFC 10073 does, without
        /// parameters.
        /// </summary>
        public static Boolean TryGetComposite(AlgorithmIdentifier?                                   Algorithm,
                                              [NotNullWhen(true)] out CompositeMLDsaParameters?      Composite)
        {

            Composite = Algorithm is not null && Algorithm.Parameters is null
                            ? CompositeMLDsaParameters.TryGetFor(Algorithm.Algorithm.Id)
                            : null;

            return Composite is not null;

        }

        #endregion


        #region ToSubjectPublicKeyInfo(PublicKey)

        /// <summary>
        /// The SubjectPublicKeyInfo of a composite public key.
        /// </summary>
        public static SubjectPublicKeyInfo ToSubjectPublicKeyInfo(this CompositeMLDsaPublicKeyParameters PublicKey)
            => new (AlgorithmIdentifier(PublicKey.Parameters), PublicKey.GetEncoded());

        #endregion

        #region TryParsePublicKey(SubjectPublicKeyInfo, out PublicKey)

        /// <summary>
        /// A composite public key from a SubjectPublicKeyInfo, if it holds one.
        /// </summary>
        public static Boolean TryParsePublicKey(SubjectPublicKeyInfo                                         SubjectPublicKeyInfo,
                                                [NotNullWhen(true)] out CompositeMLDsaPublicKeyParameters?   PublicKey)
        {

            PublicKey = null;

            if (!TryGetComposite(SubjectPublicKeyInfo.Algorithm, out var composite))
                return false;

            try
            {
                PublicKey = CompositeMLDsaPublicKeyParameters.FromEncoding(composite, SubjectPublicKeyInfo.PublicKey.GetOctets());
                return true;
            }
            catch
            {
                return false;
            }

        }

        #endregion

        #region ToPrivateKeyInfo(PrivateKey) / TryParsePrivateKey(PrivateKeyInfo, out PrivateKey)

        /// <summary>
        /// The PKCS#8 PrivateKeyInfo of a composite private key [RFC 10073,
        /// Section 5.3]: the raw seed and key in its OCTET STRING - built as
        /// a sequence, because Bouncy Castle's constructor writes whatever it
        /// is given into an OCTET STRING of its own.
        /// </summary>
        public static PrivateKeyInfo ToPrivateKeyInfo(this CompositeMLDsaPrivateKeyParameters PrivateKey)
            => PrivateKeyInfo.GetInstance(new DerSequence(
                   DerInteger.Zero,
                   AlgorithmIdentifier(PrivateKey.Parameters),
                   new DerOctetString(PrivateKey.GetEncoded())
               ));

        /// <summary>
        /// A composite private key from a PKCS#8 PrivateKeyInfo, if it holds one.
        /// </summary>
        public static Boolean TryParsePrivateKey(PrivateKeyInfo                                                PrivateKeyInfo,
                                                 [NotNullWhen(true)] out CompositeMLDsaPrivateKeyParameters?   PrivateKey)
        {

            PrivateKey = null;

            if (!TryGetComposite(PrivateKeyInfo.PrivateKeyAlgorithm, out var composite))
                return false;

            try
            {
                PrivateKey = CompositeMLDsaPrivateKeyParameters.FromEncoding(composite, PrivateKeyInfo.PrivateKey.GetOctets());
                return true;
            }
            catch
            {
                return false;
            }

        }

        #endregion


        #region (class) SignatureFactory

        /// <summary>
        /// Issues certificates and requests with a composite private key.
        /// </summary>
        public sealed class SignatureFactory(CompositeMLDsaPrivateKeyParameters  PrivateKey,
                                             SecureRandom?                       Random   = null) : ISignatureFactory
        {

            public Object AlgorithmDetails
                => AlgorithmIdentifier(PrivateKey.Parameters);

            public IStreamCalculator<IBlockResult> CreateCalculator()
            {

                var signer = new CompositeMLDsaSigner(PrivateKey.Parameters);

                signer.Init(true, Random is not null
                                      ? new Org.BouncyCastle.Crypto.Parameters.ParametersWithRandom(PrivateKey, Random)
                                      : PrivateKey);

                return new SignatureCalculator(signer);

            }

        }

        #endregion

        #region (class) VerifierFactory / VerifierFactoryProvider

        /// <summary>
        /// Verifies certificates and requests with a composite public key.
        /// </summary>
        public sealed class VerifierFactory(CompositeMLDsaPublicKeyParameters PublicKey) : IVerifierFactory
        {

            public Object AlgorithmDetails
                => AlgorithmIdentifier(PublicKey.Parameters);

            public IStreamCalculator<IVerifier> CreateCalculator()
            {

                var signer = new CompositeMLDsaSigner(PublicKey.Parameters);
                signer.Init(false, PublicKey);

                return new VerifierCalculator(signer);

            }

        }

        /// <summary>
        /// A verifier of a composite public key for the algorithm a
        /// certificate names - refusing any other algorithm, so that a
        /// certificate signed with one component alone can not pass.
        /// </summary>
        public sealed class VerifierFactoryProvider(CompositeMLDsaPublicKeyParameters PublicKey) : IVerifierFactoryProvider
        {

            public IVerifierFactory CreateVerifierFactory(Object AlgorithmDetails)
            {

                if (AlgorithmDetails is not AlgorithmIdentifier algorithm ||
                    !TryGetComposite(algorithm, out var composite) ||
                    composite != PublicKey.Parameters)
                {
                    throw new InvalidOperationException($"The signature algorithm is not {PublicKey.Parameters.Name}, the algorithm of the issuer's key!");
                }

                return new VerifierFactory(PublicKey);

            }

        }

        #endregion

        #region (private classes) SignatureCalculator / VerifierCalculator

        private sealed class SignerStream(ISigner Signer) : Stream
        {

            public override Boolean CanRead   => false;
            public override Boolean CanSeek   => false;
            public override Boolean CanWrite  => true;
            public override Int64   Length    => throw new NotSupportedException();
            public override Int64   Position  { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

            public override void   Write(Byte[] Buffer, Int32 Offset, Int32 Count) => Signer.BlockUpdate(Buffer, Offset, Count);
            public override void   Write(ReadOnlySpan<Byte> Buffer)               => Signer.BlockUpdate(Buffer);
            public override void   WriteByte(Byte Value)                          => Signer.Update(Value);
            public override void   Flush() { }
            public override Int32  Read(Byte[] Buffer, Int32 Offset, Int32 Count) => throw new NotSupportedException();
            public override Int64  Seek(Int64 Offset, SeekOrigin Origin)          => throw new NotSupportedException();
            public override void   SetLength(Int64 Value)                         => throw new NotSupportedException();

        }

        private sealed class SignatureCalculator(ISigner Signer) : IStreamCalculator<IBlockResult>
        {

            public Stream Stream { get; } = new SignerStream(Signer);

            public IBlockResult GetResult()
                => new BlockResult(Signer.GenerateSignature());

        }

        private sealed class BlockResult(Byte[] Result) : IBlockResult
        {

            public Byte[] Collect()
                => Result.ToArray();

            public Int32 Collect(Byte[] Buffer, Int32 Offset)
            {
                Result.CopyTo(Buffer, Offset);
                return Result.Length;
            }

            public Int32 Collect(Span<Byte> Output)
            {
                Result.CopyTo(Output);
                return Result.Length;
            }

            public Int32 GetMaxResultLength()
                => Result.Length;

        }

        private sealed class VerifierCalculator(ISigner Signer) : IStreamCalculator<IVerifier>
        {

            public Stream Stream { get; } = new SignerStream(Signer);

            public IVerifier GetResult()
                => new Verifier(Signer);

        }

        private sealed class Verifier(ISigner Signer) : IVerifier
        {

            public Boolean IsVerified(Byte[] Data)
                => Signer.VerifySignature(Data);

            public Boolean IsVerified(Byte[] Source, Int32 Offset, Int32 Length)
                => Signer.VerifySignature(Source.AsSpan(Offset, Length).ToArray());

        }

        #endregion


        #region TryVerify(Certificate, IssuerPublicKey)

        /// <summary>
        /// Whether a certificate is signed by the given composite public key.
        /// </summary>
        public static Boolean TryVerify(X509Certificate                     Certificate,
                                        CompositeMLDsaPublicKeyParameters   IssuerPublicKey)
        {

            try
            {
                Certificate.Verify(new VerifierFactoryProvider(IssuerPublicKey));
                return true;
            }
            catch
            {
                return false;
            }

        }

        #endregion

        #region TryVerify(Request, out PublicKey)

        /// <summary>
        /// Whether a certification request of a composite key is signed by
        /// that key, the proof that whoever asks holds it. Bouncy Castle can
        /// not tell, as it does not know the key.
        /// </summary>
        public static Boolean TryVerify(Pkcs10CertificationRequest                                    Request,
                                        [NotNullWhen(true)] out CompositeMLDsaPublicKeyParameters?    PublicKey)
        {

            PublicKey = null;

            var info = Request.GetCertificationRequestInfo();

            if (!TryParsePublicKey(info.SubjectPublicKeyInfo, out var publicKey))
                return false;

            if (!TryGetComposite(Request.SignatureAlgorithm, out var composite) ||
                composite != publicKey.Parameters)
            {
                return false;
            }

            var signer = new CompositeMLDsaSigner(composite);
            signer.Init(false, publicKey);
            signer.BlockUpdate(info.GetDerEncoded());

            if (!signer.VerifySignature(Request.Signature.GetOctets()))
                return false;

            PublicKey = publicKey;
            return true;

        }

        #endregion

    }

}
