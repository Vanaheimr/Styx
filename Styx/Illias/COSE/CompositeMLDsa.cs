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

using System.Security.Cryptography;

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

#endregion

namespace org.GraphDefined.Vanaheimr.Illias
{

    #region CompositeMLDsaParameters

    /// <summary>
    /// A composite of ML-DSA and Ed25519 [RFC 10073]: one key that is two
    /// keys, one signature that is two signatures, and valid only where both
    /// are. Should either scheme fall - ML-DSA, being young, or Ed25519, to a
    /// quantum computer - the other still holds.
    ///
    /// Both components sign the same message representative
    ///
    ///     M' = Prefix || Label || len(ctx) || ctx || SHA-512(M)
    ///
    /// ML-DSA with the label as its context, Ed25519 as it is. The prefix and
    /// the label keep a composite signature from being taken for one of its
    /// components, or for a signature of another composite.
    /// </summary>
    public sealed class CompositeMLDsaParameters
    {

        #region Data

        /// <summary>
        /// "CompositeAlgorithmSignatures2025" [RFC 10073, Section 2.2].
        /// </summary>
        public static ReadOnlySpan<Byte> Prefix
            => "CompositeAlgorithmSignatures2025"u8;

        /// <summary>
        /// The size of an Ed25519 public key, private key and signature [RFC 8032].
        /// </summary>
        public const Int32 Ed25519KeySize        = 32;
        public const Int32 Ed25519SignatureSize  = 64;

        /// <summary>
        /// The size of the seed an ML-DSA private key is kept as [FIPS 204].
        /// </summary>
        public const Int32 MLDsaSeedSize         = 32;

        #endregion

        #region Properties

        /// <summary>
        /// The name of the composite [RFC 10073, Section 6], e.g. "MLDSA44-Ed25519-SHA512".
        /// </summary>
        public String           Name                  { get; }

        /// <summary>
        /// The label of the composite, its domain separator [RFC 10073, Section 6].
        /// </summary>
        public String           Label                 { get; }

        /// <summary>
        /// The object identifier of the composite in X.509 [RFC 10073, Section 6].
        /// </summary>
        public String           ObjectIdentifier      { get; }

        /// <summary>
        /// The ML-DSA parameter set of the composite.
        /// </summary>
        public MLDsaParameters  MLDsa                 { get; }

        /// <summary>
        /// The size of the ML-DSA public key of the composite [FIPS 204, Table 2].
        /// </summary>
        public Int32            MLDsaPublicKeySize    { get; }

        /// <summary>
        /// The size of the ML-DSA signature of the composite [FIPS 204, Table 2].
        /// </summary>
        public Int32            MLDsaSignatureSize    { get; }

        /// <summary>
        /// The size of a composite public key: ML-DSA's, then Ed25519's.
        /// </summary>
        public Int32            PublicKeySize
            => MLDsaPublicKeySize + Ed25519KeySize;

        /// <summary>
        /// The size of a composite private key: the ML-DSA seed, then the Ed25519 key.
        /// </summary>
        public Int32            PrivateKeySize
            => MLDsaSeedSize + Ed25519KeySize;

        /// <summary>
        /// The size of a composite signature: ML-DSA's, then Ed25519's.
        /// </summary>
        public Int32            SignatureSize
            => MLDsaSignatureSize + Ed25519SignatureSize;

        #endregion

        #region Constructor(s)

        private CompositeMLDsaParameters(String           Name,
                                         String           ObjectIdentifier,
                                         MLDsaParameters  MLDsa,
                                         Int32            MLDsaPublicKeySize,
                                         Int32            MLDsaSignatureSize)
        {

            this.Name                = Name;
            this.Label               = "COMPSIG-" + Name;
            this.ObjectIdentifier    = ObjectIdentifier;
            this.MLDsa               = MLDsa;
            this.MLDsaPublicKeySize  = MLDsaPublicKeySize;
            this.MLDsaSignatureSize  = MLDsaSignatureSize;

        }

        #endregion


        /// <summary>
        /// ML-DSA-44 and Ed25519, the pre-hash SHA-512 [RFC 10073, Section 6].
        /// </summary>
        public static CompositeMLDsaParameters MLDsa44Ed25519 { get; }
            = new ("MLDSA44-Ed25519-SHA512", "1.3.6.1.5.5.7.6.39", MLDsaParameters.ml_dsa_44, 1312, 2420);

        /// <summary>
        /// ML-DSA-65 and Ed25519, the pre-hash SHA-512 [RFC 10073, Section 6].
        /// </summary>
        public static CompositeMLDsaParameters MLDsa65Ed25519 { get; }
            = new ("MLDSA65-Ed25519-SHA512", "1.3.6.1.5.5.7.6.48", MLDsaParameters.ml_dsa_65, 1952, 3309);

        /// <summary>
        /// The composites this implementation knows.
        /// </summary>
        public static IEnumerable<CompositeMLDsaParameters> All
            => [ MLDsa44Ed25519, MLDsa65Ed25519 ];


        #region LabelBytes

        /// <summary>
        /// The label as the bytes that are signed: its ASCII characters.
        /// </summary>
        public Byte[] LabelBytes
            => System.Text.Encoding.ASCII.GetBytes(Label);

        #endregion

        #region MessageRepresentative(Message, Context = null)

        /// <summary>
        /// The message representative both components sign
        /// [RFC 10073, Section 3.2]:
        /// Prefix || Label || len(ctx) || ctx || SHA-512(M).
        /// </summary>
        /// <param name="Message">The message.</param>
        /// <param name="Context">The application context, empty if not given, at most 255 bytes.</param>
        public Byte[] MessageRepresentative(ReadOnlySpan<Byte>  Message,
                                            ReadOnlySpan<Byte>  Context   = default)

            => MessageRepresentativeOfHash(SHA512.HashData(Message), Context);

        /// <summary>
        /// The message representative for a message whose SHA-512 is already known.
        /// </summary>
        /// <param name="MessageHash">The SHA-512 of the message.</param>
        /// <param name="Context">The application context, empty if not given, at most 255 bytes.</param>
        public Byte[] MessageRepresentativeOfHash(ReadOnlySpan<Byte>  MessageHash,
                                                  ReadOnlySpan<Byte>  Context   = default)
        {

            if (Context.Length > 255)
                throw new ArgumentException($"The context of a composite signature must be at most 255 bytes long, but was {Context.Length} bytes long!", nameof(Context));

            if (MessageHash.Length != 64)
                throw new ArgumentException($"The SHA-512 of a message is 64 bytes long, but {MessageHash.Length} bytes were given!", nameof(MessageHash));

            var label   = LabelBytes;
            var result  = new Byte[Prefix.Length + label.Length + 1 + Context.Length + MessageHash.Length];
            var offset  = 0;

            Prefix.     CopyTo(result.AsSpan(offset)); offset += Prefix.Length;
            label.      CopyTo(result.AsSpan(offset)); offset += label. Length;
            result[offset++] = (Byte) Context.Length;
            Context.    CopyTo(result.AsSpan(offset)); offset += Context.Length;
            MessageHash.CopyTo(result.AsSpan(offset));

            return result;

        }

        #endregion

        #region TryGetFor(Name or ObjectIdentifier)

        /// <summary>
        /// The composite of the given name ("MLDSA44-Ed25519-SHA512") or
        /// object identifier, if this implementation knows it.
        /// </summary>
        public static CompositeMLDsaParameters? TryGetFor(String NameOrObjectIdentifier)

            => All.FirstOrDefault(composite => composite.Name             == NameOrObjectIdentifier ||
                                               composite.ObjectIdentifier == NameOrObjectIdentifier);

        #endregion

        #region ToString()

        public override String ToString()
            => Name;

        #endregion

    }

    #endregion

    #region CompositeMLDsaPublicKeyParameters

    /// <summary>
    /// The public key of a composite: an ML-DSA public key and an Ed25519
    /// public key, encoded one after the other [RFC 10073, Section 4.1].
    /// </summary>
    public sealed class CompositeMLDsaPublicKeyParameters : AsymmetricKeyParameter
    {

        public CompositeMLDsaParameters     Parameters  { get; }
        public MLDsaPublicKeyParameters     MLDsa       { get; }
        public Ed25519PublicKeyParameters   Ed25519     { get; }

        public CompositeMLDsaPublicKeyParameters(CompositeMLDsaParameters    Parameters,
                                                 MLDsaPublicKeyParameters    MLDsa,
                                                 Ed25519PublicKeyParameters  Ed25519)

            : base(false)

        {

            if (!MLDsa.Parameters.Equals(Parameters.MLDsa))
                throw new ArgumentException($"The ML-DSA key of the composite {Parameters.Name} must be one of {Parameters.MLDsa.Name}!", nameof(MLDsa));

            this.Parameters  = Parameters;
            this.MLDsa       = MLDsa;
            this.Ed25519     = Ed25519;

        }

        /// <summary>
        /// mldsaPK || tradPK.
        /// </summary>
        public Byte[] GetEncoded()
            => [ .. MLDsa.GetEncoded(), .. Ed25519.GetEncoded() ];

        /// <summary>
        /// A composite public key from its encoding, which has to be exactly
        /// as long as the composite says [RFC 10073, Section 3.3].
        /// </summary>
        public static CompositeMLDsaPublicKeyParameters FromEncoding(CompositeMLDsaParameters  Parameters,
                                                                     ReadOnlySpan<Byte>        Encoding)
        {

            if (Encoding.Length != Parameters.PublicKeySize)
                throw new ArgumentException($"A public key of the composite {Parameters.Name} is {Parameters.PublicKeySize} bytes long, but {Encoding.Length} bytes were given!", nameof(Encoding));

            return new (Parameters,
                        MLDsaPublicKeyParameters.FromEncoding(Parameters.MLDsa, Encoding[..Parameters.MLDsaPublicKeySize].ToArray()),
                        new Ed25519PublicKeyParameters(Encoding[Parameters.MLDsaPublicKeySize..]));

        }

        public override Boolean Equals(Object? Object)

            => Object is CompositeMLDsaPublicKeyParameters other &&
               other.Parameters == Parameters &&
               other.GetEncoded().AsSpan().SequenceEqual(GetEncoded());

        public override Int32 GetHashCode()
            => HashCode.Combine(Parameters.Name, Convert.ToHexString(GetEncoded()));

    }

    #endregion

    #region CompositeMLDsaPrivateKeyParameters

    /// <summary>
    /// The private key of a composite: the seed of the ML-DSA key and the
    /// Ed25519 private key, one after the other [RFC 10073, Section 4.2].
    /// </summary>
    public sealed class CompositeMLDsaPrivateKeyParameters : AsymmetricKeyParameter
    {

        public CompositeMLDsaParameters     Parameters  { get; }
        public MLDsaPrivateKeyParameters    MLDsa       { get; }
        public Ed25519PrivateKeyParameters  Ed25519     { get; }

        public CompositeMLDsaPrivateKeyParameters(CompositeMLDsaParameters     Parameters,
                                                  MLDsaPrivateKeyParameters    MLDsa,
                                                  Ed25519PrivateKeyParameters  Ed25519)

            : base(true)

        {

            if (!MLDsa.Parameters.Equals(Parameters.MLDsa))
                throw new ArgumentException($"The ML-DSA key of the composite {Parameters.Name} must be one of {Parameters.MLDsa.Name}!", nameof(MLDsa));

            if (MLDsa.GetSeed() is null)
                throw new ArgumentException("The ML-DSA key of a composite has to hold its seed, as the composite private key is that seed [RFC 10073, Section 4.2]!", nameof(MLDsa));

            this.Parameters  = Parameters;
            this.MLDsa       = MLDsa;
            this.Ed25519     = Ed25519;

        }

        /// <summary>
        /// mldsaSeed || tradSK.
        /// </summary>
        public Byte[] GetEncoded()
            => [ .. MLDsa.GetSeed()!, .. Ed25519.GetEncoded() ];

        /// <summary>
        /// The public key of this private key.
        /// </summary>
        public CompositeMLDsaPublicKeyParameters GetPublicKey()
            => new (Parameters, MLDsa.GetPublicKey(), Ed25519.GeneratePublicKey());

        /// <summary>
        /// A composite private key from its encoding: 32 bytes of ML-DSA seed,
        /// 32 bytes of Ed25519 key.
        /// </summary>
        public static CompositeMLDsaPrivateKeyParameters FromEncoding(CompositeMLDsaParameters  Parameters,
                                                                      ReadOnlySpan<Byte>        Encoding)
        {

            if (Encoding.Length != Parameters.PrivateKeySize)
                throw new ArgumentException($"A private key of the composite {Parameters.Name} is {Parameters.PrivateKeySize} bytes long, but {Encoding.Length} bytes were given!", nameof(Encoding));

            return new (Parameters,
                        MLDsaPrivateKeyParameters.FromSeed(Parameters.MLDsa, Encoding[..CompositeMLDsaParameters.MLDsaSeedSize].ToArray()),
                        new Ed25519PrivateKeyParameters(Encoding[CompositeMLDsaParameters.MLDsaSeedSize..]));

        }

        /// <summary>
        /// A new composite private key, both components drawn fresh
        /// [RFC 10073, Section 3.1].
        /// </summary>
        public static CompositeMLDsaPrivateKeyParameters Generate(CompositeMLDsaParameters  Parameters,
                                                                  SecureRandom?             Random   = null)
        {

            Random ??= new SecureRandom();

            var seed = new Byte[CompositeMLDsaParameters.MLDsaSeedSize];
            Random.NextBytes(seed);

            return new (Parameters,
                        MLDsaPrivateKeyParameters.FromSeed(Parameters.MLDsa, seed),
                        new Ed25519PrivateKeyParameters(Random));

        }

        /// <summary>
        /// A new composite key pair.
        /// </summary>
        public static AsymmetricCipherKeyPair GenerateKeyPair(CompositeMLDsaParameters  Parameters,
                                                              SecureRandom?             Random   = null)
        {

            var privateKey = Generate(Parameters, Random);

            return new (privateKey.GetPublicKey(), privateKey);

        }

    }

    #endregion

    #region CompositeMLDsaSigner

    /// <summary>
    /// Signs and verifies composite signatures [RFC 10073, Sections 3.2 and
    /// 3.3]. The message is hashed as it comes; the components see only the
    /// message representative.
    ///
    /// ML-DSA is randomized unless asked to be deterministic; Ed25519 is
    /// deterministic anyway. Either way a verifier can not tell, and both are
    /// valid.
    /// </summary>
    public sealed class CompositeMLDsaSigner : ISigner
    {

        #region Data

        private readonly CompositeMLDsaParameters  parameters;
        private readonly Boolean                   deterministic;
        private readonly Byte[]                    context;
        private readonly Sha512Digest              digest = new ();

        private AsymmetricKeyParameter?            key;
        private SecureRandom?                      random;
        private Boolean                            forSigning;

        #endregion

        #region Constructor(s)

        /// <summary>
        /// A signer of the given composite.
        /// </summary>
        /// <param name="Parameters">The composite.</param>
        /// <param name="Deterministic">Whether ML-DSA signs deterministically [FIPS 204, Section 3.4].</param>
        /// <param name="Context">The application context, empty if not given - as COSE has it.</param>
        public CompositeMLDsaSigner(CompositeMLDsaParameters  Parameters,
                                    Boolean                   Deterministic   = false,
                                    Byte[]?                   Context         = null)
        {

            if (Context?.Length > 255)
                throw new ArgumentException($"The context of a composite signature must be at most 255 bytes long, but was {Context.Length} bytes long!", nameof(Context));

            this.parameters     = Parameters;
            this.deterministic  = Deterministic;
            this.context        = Context ?? [];

        }

        #endregion


        public String AlgorithmName
            => parameters.Name;

        #region Init(ForSigning, Parameters)

        public void Init(Boolean ForSigning, ICipherParameters Parameters)
        {

            random = null;

            if (Parameters is ParametersWithRandom withRandom)
            {
                random      = withRandom.Random;
                Parameters  = withRandom.Parameters;
            }

            switch (Parameters)
            {

                case CompositeMLDsaPrivateKeyParameters privateKey when ForSigning:
                    if (privateKey.Parameters != parameters)
                        throw new ArgumentException($"A signer of {parameters.Name} can not sign with a key of {privateKey.Parameters.Name}!");
                    break;

                case CompositeMLDsaPublicKeyParameters publicKey when !ForSigning:
                    if (publicKey.Parameters != parameters)
                        throw new ArgumentException($"A signer of {parameters.Name} can not verify with a key of {publicKey.Parameters.Name}!");
                    break;

                default:
                    throw new ArgumentException(ForSigning
                                                    ? $"A signer of {parameters.Name} signs with a composite private key, not with a {Parameters.GetType().Name}!"
                                                    : $"A signer of {parameters.Name} verifies with a composite public key, not with a {Parameters.GetType().Name}!");

            }

            key         = (AsymmetricKeyParameter) Parameters;
            forSigning  = ForSigning;

            Reset();

        }

        #endregion

        #region Update / BlockUpdate / Reset

        public void Update(Byte Input)
            => digest.Update(Input);

        public void BlockUpdate(Byte[] Input, Int32 InOff, Int32 InLen)
            => digest.BlockUpdate(Input, InOff, InLen);

        public void BlockUpdate(ReadOnlySpan<Byte> Input)
            => digest.BlockUpdate(Input);

        public void Reset()
            => digest.Reset();

        public Int32 GetMaxSignatureSize()
            => parameters.SignatureSize;

        #endregion

        #region (private) TakeMessageRepresentative()

        private Byte[] TakeMessageRepresentative()
        {

            var hash = new Byte[64];
            digest.DoFinal(hash, 0);

            return parameters.MessageRepresentativeOfHash(hash, context);

        }

        #endregion

        #region GenerateSignature()

        /// <summary>
        /// mldsaSig || tradSig [RFC 10073, Section 3.2].
        /// </summary>
        public Byte[] GenerateSignature()
        {

            if (!forSigning || key is not CompositeMLDsaPrivateKeyParameters privateKey)
                throw new InvalidOperationException("The composite signer was not initialised to sign!");

            var representative  = TakeMessageRepresentative();

            var mlDsa           = new MLDsaSigner(parameters.MLDsa, deterministic);
            mlDsa.Init(true, ParameterUtilities.WithContext(random is not null && !deterministic
                                                                ? new ParametersWithRandom(privateKey.MLDsa, random)
                                                                : privateKey.MLDsa,
                                                            parameters.LabelBytes));
            mlDsa.BlockUpdate(representative);

            var ed25519         = new Ed25519Signer();
            ed25519.Init(true, privateKey.Ed25519);
            ed25519.BlockUpdate(representative);

            return [ .. mlDsa.GenerateSignature(), .. ed25519.GenerateSignature() ];

        }

        #endregion

        #region VerifySignature(Signature)

        /// <summary>
        /// Valid only if both components are [RFC 10073, Section 3.3].
        /// </summary>
        public Boolean VerifySignature(Byte[] Signature)
        {

            if (forSigning || key is not CompositeMLDsaPublicKeyParameters publicKey)
                throw new InvalidOperationException("The composite signer was not initialised to verify!");

            var representative = TakeMessageRepresentative();

            if (Signature.Length != parameters.SignatureSize)
                return false;

            var mlDsa = new MLDsaSigner(parameters.MLDsa, false);
            mlDsa.Init(false, ParameterUtilities.WithContext(publicKey.MLDsa, parameters.LabelBytes));
            mlDsa.BlockUpdate(representative);

            if (!mlDsa.VerifySignature(Signature[..parameters.MLDsaSignatureSize]))
                return false;

            var ed25519 = new Ed25519Signer();
            ed25519.Init(false, publicKey.Ed25519);
            ed25519.BlockUpdate(representative);

            return ed25519.VerifySignature(Signature[parameters.MLDsaSignatureSize..]);

        }

        #endregion

    }

    #endregion

}
