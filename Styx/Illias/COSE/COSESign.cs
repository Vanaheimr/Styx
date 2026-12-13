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

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Crypto.Parameters;

#endregion

namespace org.GraphDefined.Vanaheimr.Illias
{

    /// <summary>
    /// A COSE_Sign message [RFC 9052, Section 4.1]: A payload signed by one
    /// or more signers, tagged with CBOR tag 98.
    ///
    /// <code>
    /// COSE_Sign = [
    ///     protected   : bstr .cbor header_map,   ; the body headers
    ///     unprotected : header_map,
    ///     payload     : bstr / nil,              ; nil = detached
    ///     signatures  : [+ COSE_Signature]
    /// ]
    /// </code>
    ///
    /// Each signature is computed over the Sig_structure
    /// ["Signature", body_protected, sign_protected, external_aad, payload]
    /// [RFC 9052, Section 4.4], which differs from the four-element structure
    /// of a COSE_Sign1 by the protected header bucket of the individual
    /// signature.
    ///
    /// The signatures are independent of one another: Each covers the body,
    /// its own header bucket and the payload, but never another signature.
    /// A second party can therefore sign an existing message later on, with
    /// its own key and its own algorithm, without invalidating - or even
    /// seeing - the first signature. That is the "the meter signs, the
    /// backend counter-signs" arrangement.
    ///
    /// A signature over another signature is a different thing entirely, the
    /// counter signature of RFC 9338, which is not implemented here.
    /// </summary>
    public sealed class COSESign
    {

        #region Data

        /// <summary>
        /// The context text string of a COSE_Sign signature
        /// [RFC 9052, Section 4.4].
        /// </summary>
        public const String SignatureContext = "Signature";

        private readonly COSESignature[] signatures;

        #endregion

        #region Properties

        /// <summary>
        /// The serialized protected header bucket of the message body,
        /// exactly as signed and as received: A zero-length byte string when
        /// there are no protected header parameters.
        /// </summary>
        public Byte[]                          ProtectedHeaderBytes

            => COSEOwnership.CopyBytes(protectedHeaderBytes);

        private readonly Byte[] protectedHeaderBytes;

        /// <summary>
        /// The protected header parameters of the message body,
        /// which every signature covers.
        /// </summary>
        public COSEHeaders                     ProtectedHeader         { get; }

        /// <summary>
        /// The unprotected header parameters of the message body, which no
        /// signature covers and which therefore must not be trusted after a
        /// successful verification.
        /// </summary>
        public COSEHeaders                     UnprotectedHeader       { get; }

        /// <summary>
        /// The signed payload, or null when the payload is detached and thus
        /// transported outside of this message.
        /// </summary>
        public Byte[]?                         Payload

            => COSEOwnership.CopyBytes(payload);

        private readonly Byte[]? payload;

        /// <summary>
        /// The signatures, in the order they appear within the message.
        /// </summary>
        public IReadOnlyList<COSESignature>    Signatures

            => Array.AsReadOnly(signatures);

        /// <summary>
        /// Whether this message is wrapped within CBOR tag 98.
        /// </summary>
        public Boolean                         IsTagged                { get; }

        /// <summary>
        /// Whether the payload is detached.
        /// </summary>
        public Boolean                         IsDetached

            => payload is null;

        #endregion

        #region Constructor(s)

        /// <summary>
        /// Create a new COSE_Sign message from its parts.
        /// </summary>
        /// <param name="ProtectedHeaderBytes">The serialized protected header bucket of the message body, which every signature covers byte by byte.</param>
        /// <param name="UnprotectedHeader">The unprotected header parameters of the message body.</param>
        /// <param name="Payload">The signed payload, or null when detached.</param>
        /// <param name="Signatures">The signatures, of which there has to be at least one.</param>
        /// <param name="IsTagged">Whether the message is wrapped within CBOR tag 98.</param>
        public COSESign(Byte[]                      ProtectedHeaderBytes,
                        COSEHeaders?                UnprotectedHeader,
                        Byte[]?                     Payload,
                        IEnumerable<COSESignature>  Signatures,
                        Boolean                     IsTagged   = true)
        {

            this.protectedHeaderBytes = COSEOwnership.CopyBytes(ProtectedHeaderBytes);

            if (!COSEHeaders.TryParseProtected(this.protectedHeaderBytes, out var protectedHeader, out var errorResponse, out var cause))
                throw COSECodec.Failure($"The protected header bucket of the message body is invalid: {errorResponse}", cause);

            this.signatures            = Signatures.ToArray();

            if (this.signatures.Length == 0)
                throw new COSEException("A COSE_Sign message must carry at least one signature!");

            this.ProtectedHeader       = protectedHeader;
            this.UnprotectedHeader     = UnprotectedHeader ?? COSEHeaders.Empty;
            this.payload               = COSEOwnership.CopyBytes(Payload);
            this.IsTagged              = IsTagged;

        }

        #endregion


        #region (static) ToBeSigned(BodyProtectedHeaderBytes, SignatureProtectedHeaderBytes, Payload, ExternalAAD = null)

        /// <summary>
        /// Return the encoded Sig_structure of one signature of a COSE_Sign
        /// message [RFC 9052, Section 4.4], which is the byte string an ECDSA
        /// signer actually signs:
        ///
        /// <code>
        /// Sig_structure = [
        ///     context        : "Signature",
        ///     body_protected : empty_or_serialized_map,
        ///     sign_protected : empty_or_serialized_map,
        ///     external_aad   : bstr,
        ///     payload        : bstr
        /// ]
        /// </code>
        ///
        /// This is public on purpose: Whenever the signing key does not live
        /// in this process - a meter, a smart card, a hardware security
        /// module - this is the input to hand over.
        /// </summary>
        /// <param name="BodyProtectedHeaderBytes">The serialized protected header bucket of the message body.</param>
        /// <param name="SignatureProtectedHeaderBytes">The serialized protected header bucket of the individual signature.</param>
        /// <param name="Payload">The payload, also when it is transported detached.</param>
        /// <param name="ExternalAAD">Optional externally supplied data that is signed along with the payload without being transported within the message.</param>
        public static Byte[] ToBeSigned(Byte[]   BodyProtectedHeaderBytes,
                                        Byte[]   SignatureProtectedHeaderBytes,
                                        Byte[]   Payload,
                                        Byte[]?  ExternalAAD   = null)
        {

            var writer = new CBORWriter();

            writer.WriteStartArray(5);
            writer.WriteTextString(SignatureContext);
            writer.WriteByteString(BodyProtectedHeaderBytes);
            writer.WriteByteString(SignatureProtectedHeaderBytes);
            writer.WriteByteString(ExternalAAD ?? []);
            writer.WriteByteString(Payload);
            writer.WriteEndArray();

            return writer.ToByteArray();

        }

        #endregion

        #region ToBeSigned(Signature, ExternalAAD = null, DetachedPayload = null)

        /// <summary>
        /// Return the encoded Sig_structure of the given signature of this
        /// message [RFC 9052, Section 4.4].
        /// </summary>
        /// <param name="Signature">One of the signatures of this message.</param>
        /// <param name="ExternalAAD">Optional externally supplied data that is signed along with the payload without being transported within the message.</param>
        /// <param name="DetachedPayload">The payload, when this message carries a detached one.</param>
        public Byte[] ToBeSigned(COSESignature  Signature,
                                 Byte[]?        ExternalAAD       = null,
                                 Byte[]?        DetachedPayload   = null)
        {

            if (!TryGetPayload(DetachedPayload, out var payload, out var errorResponse))
                throw new COSEException(errorResponse);

            return ToBeSigned(ProtectedHeaderBytes,
                              Signature.ProtectedHeaderBytes,
                              payload,
                              ExternalAAD);

        }

        #endregion

        #region (private) TryGetPayload(DetachedPayload, out Payload, out ErrorResponse)

        /// <summary>
        /// Resolve which payload the signatures are computed over: The one
        /// carried within the message, or the detached one supplied by the
        /// caller. Supplying both is rejected, because there would be no way
        /// to tell which of the two the verification result refers to.
        /// </summary>
        private Boolean TryGetPayload(Byte[]?                          DetachedPayload,
                                      [NotNullWhen(true)]  out Byte[]? Payload,
                                      [NotNullWhen(false)] out String? ErrorResponse)
        {

            if (this.payload is not null)
            {

                if (DetachedPayload is not null)
                {
                    Payload        = null;
                    ErrorResponse  = "This COSE_Sign message carries its payload, therefore no detached payload must be supplied!";
                    return false;
                }

                Payload        = this.payload;
                ErrorResponse  = null;
                return true;

            }

            if (DetachedPayload is null)
            {
                Payload        = null;
                ErrorResponse  = "The payload of this COSE_Sign message is detached, therefore it must be supplied for the signature to be computed!";
                return false;
            }

            Payload        = DetachedPayload;
            ErrorResponse  = null;
            return true;

        }

        #endregion


        #region (static) Sign(Payload, PrivateKey, Algorithm, KeyIdentifier = null, ...)

        /// <summary>
        /// Sign the given payload, creating a COSE_Sign message with its
        /// first signature. Further signers are added afterwards via
        /// AddSignature, which is what makes this message type worth its
        /// extra bytes over a COSE_Sign1.
        /// </summary>
        /// <param name="Payload">The payload to sign.</param>
        /// <param name="PrivateKey">An elliptic curve private key.</param>
        /// <param name="Algorithm">The signature algorithm.</param>
        /// <param name="KeyIdentifier">An optional key identifier.</param>
        /// <param name="ExternalAAD">Optional externally supplied data that is signed along with the payload without being transported within the message.</param>
        /// <param name="DetachPayload">Whether to omit the payload from the message.</param>
        /// <param name="Tagged">Whether to wrap the message within CBOR tag 98.</param>
        /// <param name="Random">An optional source of randomness for the ECDSA nonce.</param>
        /// <param name="CanonicalizePayload">Whether to rewrite a CBOR payload in the deterministic encoding of RFC 8949, Section 4.2.1 before signing it, so that a receiver who parses and re-serializes it arrives at the very bytes this signature covers. A payload that is not CBOR is signed as it is. Not to be confused with Deterministic, which is about the ECDSA nonce rather than about the bytes.</param>
        public static COSESign Sign(Byte[]                  Payload,
                                    AsymmetricKeyParameter  PrivateKey,
                                    COSEAlgorithm           Algorithm,
                                    Byte[]?                 KeyIdentifier         = null,
                                    Byte[]?                 ExternalAAD           = null,
                                    Boolean                 DetachPayload         = false,
                                    Boolean                 Tagged                = true,
                                    SecureRandom?           Random                = null,
                                    Boolean                 Deterministic         = false,
                                    Boolean                 CanonicalizePayload   = true)

            => Sign(Payload,
                    PrivateKey,
                    COSEHeaders.Create(Algorithm),
                    KeyIdentifier is not null
                        ? COSEHeaders.Create(null, KeyIdentifier)
                        : COSEHeaders.Empty,
                    ExternalAAD,
                    DetachPayload,
                    Tagged,
                    null,
                    null,
                    Random,
                    Deterministic,
                    CanonicalizePayload);

        #endregion

        #region (static) Sign(Payload, PrivateKey, SignatureProtectedHeader, ...)

        /// <summary>
        /// Sign the given payload with full control over all four header
        /// buckets: The two of the message body, which every signature
        /// covers, and the two of this first signature.
        /// </summary>
        /// <param name="Payload">The payload to sign.</param>
        /// <param name="PrivateKey">An elliptic curve private key.</param>
        /// <param name="SignatureProtectedHeader">The protected header parameters of this signature, which must name the signature algorithm.</param>
        /// <param name="SignatureUnprotectedHeader">The optional unprotected header parameters of this signature.</param>
        /// <param name="ExternalAAD">Optional externally supplied data that is signed along with the payload without being transported within the message.</param>
        /// <param name="DetachPayload">Whether to omit the payload from the message.</param>
        /// <param name="Tagged">Whether to wrap the message within CBOR tag 98.</param>
        /// <param name="BodyProtectedHeader">The optional protected header parameters of the message body.</param>
        /// <param name="BodyUnprotectedHeader">The optional unprotected header parameters of the message body.</param>
        /// <param name="Random">An optional source of randomness for the ECDSA nonce.</param>
        /// <param name="CanonicalizePayload">Whether to rewrite a CBOR payload in the deterministic encoding of RFC 8949, Section 4.2.1 before signing it, so that a receiver who parses and re-serializes it arrives at the very bytes this signature covers. A payload that is not CBOR is signed as it is. Not to be confused with Deterministic, which is about the ECDSA nonce rather than about the bytes.</param>
        public static COSESign Sign(Byte[]                  Payload,
                                    AsymmetricKeyParameter  PrivateKey,
                                    COSEHeaders             SignatureProtectedHeader,
                                    COSEHeaders?            SignatureUnprotectedHeader   = null,
                                    Byte[]?                 ExternalAAD                  = null,
                                    Boolean                 DetachPayload                = false,
                                    Boolean                 Tagged                       = true,
                                    COSEHeaders?            BodyProtectedHeader          = null,
                                    COSEHeaders?            BodyUnprotectedHeader        = null,
                                    SecureRandom?           Random                       = null,
                                    Boolean                 Deterministic                = false,
                                    Boolean                 CanonicalizePayload          = true)
        {

            var algorithm                = SignatureProtectedHeader.Algorithm
                                               ?? throw new COSEException("The protected header bucket of the signature must name the signature algorithm!");

            if (SignatureUnprotectedHeader?.PermitsAlgorithm(algorithm) == false)
                throw new COSEException("Conflicting or unsupported alg header!");

            var bodyProtectedBytes       = (BodyProtectedHeader ?? COSEHeaders.Empty).ToProtectedByteArray();
            var signatureProtectedBytes  = SignatureProtectedHeader.ToProtectedByteArray();

            var payload                  = CanonicalizePayload
                                               ? COSEPayload.Canonicalize(Payload)
                                               : Payload;

            // A detached payload is the caller's to transmit, and every
            // further signer added later signs the very same bytes. Rewriting
            // them here would sign a spelling nobody else has.
            if (DetachPayload && !payload.AsSpan().SequenceEqual(Payload))
                throw new COSEException("The payload of this COSE_Sign message is detached, so canonicalizing it here would sign bytes that nobody holds: Canonicalize the payload yourself (COSEPayload.Canonicalize), sign and transmit those, or pass CanonicalizePayload: false to sign the payload exactly as it is!");

            var signature                = algorithm.Sign(
                                               ToBeSigned(bodyProtectedBytes, signatureProtectedBytes, payload, ExternalAAD),
                                               PrivateKey,
                                               Random,
                                               Deterministic
                                           );

            return new COSESign(
                       bodyProtectedBytes,
                       BodyUnprotectedHeader,
                       DetachPayload ? null : payload,
                       [
                           new COSESignature(
                               signatureProtectedBytes,
                               SignatureUnprotectedHeader,
                               signature
                           )
                       ],
                       Tagged
                   );

        }

        #endregion

        #region AddSignature(PrivateKey, Algorithm, KeyIdentifier = null, ...)

        /// <summary>
        /// Return a copy of this message with one more signature over the
        /// very same payload. The existing signatures stay valid, as none of
        /// them ever covered the others.
        /// </summary>
        /// <param name="PrivateKey">An elliptic curve private key.</param>
        /// <param name="Algorithm">The signature algorithm.</param>
        /// <param name="KeyIdentifier">An optional key identifier.</param>
        /// <param name="ExternalAAD">Optional externally supplied data that is signed along with the payload without being transported within the message.</param>
        /// <param name="DetachedPayload">The payload, when this message carries a detached one.</param>
        /// <param name="Random">An optional source of randomness for the ECDSA nonce.</param>
        public COSESign AddSignature(AsymmetricKeyParameter  PrivateKey,
                                     COSEAlgorithm           Algorithm,
                                     Byte[]?                 KeyIdentifier     = null,
                                     Byte[]?                 ExternalAAD       = null,
                                     Byte[]?                 DetachedPayload   = null,
                                     SecureRandom?           Random            = null,
                                     Boolean                 Deterministic     = false)

            => AddSignature(PrivateKey,
                            COSEHeaders.Create(Algorithm),
                            KeyIdentifier is not null
                                ? COSEHeaders.Create(null, KeyIdentifier)
                                : COSEHeaders.Empty,
                            ExternalAAD,
                            DetachedPayload,
                            Random,
                            Deterministic);

        #endregion

        #region AddSignature(PrivateKey, SignatureProtectedHeader, SignatureUnprotectedHeader = null, ...)

        /// <summary>
        /// Return a copy of this message with one more signature over the
        /// very same payload, with full control over the header buckets of
        /// that signature.
        /// </summary>
        /// <param name="PrivateKey">An elliptic curve private key.</param>
        /// <param name="SignatureProtectedHeader">The protected header parameters of the new signature, which must name the signature algorithm.</param>
        /// <param name="SignatureUnprotectedHeader">The optional unprotected header parameters of the new signature.</param>
        /// <param name="ExternalAAD">Optional externally supplied data that is signed along with the payload without being transported within the message.</param>
        /// <param name="DetachedPayload">The payload, when this message carries a detached one.</param>
        /// <param name="Random">An optional source of randomness for the ECDSA nonce.</param>
        public COSESign AddSignature(AsymmetricKeyParameter  PrivateKey,
                                     COSEHeaders             SignatureProtectedHeader,
                                     COSEHeaders?            SignatureUnprotectedHeader   = null,
                                     Byte[]?                 ExternalAAD                  = null,
                                     Byte[]?                 DetachedPayload              = null,
                                     SecureRandom?           Random                       = null,
                                     Boolean                 Deterministic                = false)
        {

            var algorithm                = SignatureProtectedHeader.Algorithm
                                               ?? throw new COSEException("The protected header bucket of the signature must name the signature algorithm!");

            if (SignatureUnprotectedHeader?.PermitsAlgorithm(algorithm) == false)
                throw new COSEException("Conflicting or unsupported alg header!");

            if (!TryGetPayload(DetachedPayload, out var payload, out var errorResponse))
                throw new COSEException(errorResponse);

            var signatureProtectedBytes  = SignatureProtectedHeader.ToProtectedByteArray();

            var signature                = algorithm.Sign(
                                               ToBeSigned(ProtectedHeaderBytes, signatureProtectedBytes, payload, ExternalAAD),
                                               PrivateKey,
                                               Random,
                                               Deterministic
                                           );

            return new COSESign(
                       ProtectedHeaderBytes,
                       UnprotectedHeader,
                       Payload,
                       [
                           .. signatures,
                           new COSESignature(
                               signatureProtectedBytes,
                               SignatureUnprotectedHeader,
                               signature
                           )
                       ],
                       IsTagged
                   );

        }

        #endregion


        #region (static) Sign(Payload, Key, ...)

        /// <summary>
        /// Sign the given payload with the given COSE key, taking the
        /// signature algorithm and the key identifier from the key itself.
        /// The key must be allowed to sign with its algorithm [RFC 9052,
        /// Section 7.1].
        /// </summary>
        /// <param name="Payload">The payload to sign.</param>
        /// <param name="Key">A COSE key holding private key material, an algorithm and an optional key identifier.</param>
        /// <param name="ExternalAAD">Optional externally supplied data that is signed along with the payload without being transported within the message.</param>
        /// <param name="DetachPayload">Whether to omit the payload from the message.</param>
        /// <param name="Tagged">Whether to wrap the message within CBOR tag 98.</param>
        /// <param name="Random">An optional source of randomness for the ECDSA nonce.</param>
        /// <param name="CanonicalizePayload">Whether to rewrite a CBOR payload in the deterministic encoding of RFC 8949, Section 4.2.1 before signing it.</param>
        public static COSESign Sign(Byte[]          Payload,
                                    COSEKey         Key,
                                    Byte[]?         ExternalAAD           = null,
                                    Boolean         DetachPayload         = false,
                                    Boolean         Tagged                = true,
                                    SecureRandom?   Random                = null,
                                    Boolean         Deterministic         = false,
                                    Boolean         CanonicalizePayload   = true)
        {

            var algorithm = SigningAlgorithmOf(Key);

            return Sign(Payload,
                        Key.ToPrivateKey(),
                        algorithm,
                        Key.KeyIdentifier,
                        ExternalAAD,
                        DetachPayload,
                        Tagged,
                        Random,
                        Deterministic,
                        CanonicalizePayload);

        }

        #endregion

        #region AddSignature(Key, ...)

        /// <summary>
        /// Return a copy of this message with one more signature over the
        /// very same payload, made with the given COSE key, which must be
        /// allowed to sign with its algorithm [RFC 9052, Section 7.1].
        /// </summary>
        /// <param name="Key">A COSE key holding private key material, an algorithm and an optional key identifier.</param>
        /// <param name="ExternalAAD">Optional externally supplied data that is signed along with the payload without being transported within the message.</param>
        /// <param name="DetachedPayload">The payload, when this message carries a detached one.</param>
        /// <param name="Random">An optional source of randomness for the ECDSA nonce.</param>
        public COSESign AddSignature(COSEKey         Key,
                                     Byte[]?         ExternalAAD       = null,
                                     Byte[]?         DetachedPayload   = null,
                                     SecureRandom?   Random            = null,
                                     Boolean         Deterministic     = false)
        {

            var algorithm = SigningAlgorithmOf(Key);

            return AddSignature(Key.ToPrivateKey(),
                                algorithm,
                                Key.KeyIdentifier,
                                ExternalAAD,
                                DetachedPayload,
                                Random,
                                Deterministic);

        }

        private static COSEAlgorithm SigningAlgorithmOf(COSEKey Key)
        {

            var algorithm = Key.Algorithm
                                ?? throw new COSEException("The COSE key does not name the signature algorithm to use!");

            if (!algorithm.IsSupportedForSigning)
                throw new COSEException($"'{algorithm.Name}' is not a signature algorithm!");

            Key.RequireOperation(COSEKeyOperation.Sign);
            Key.RequireAlgorithm(algorithm);

            return algorithm;

        }

        #endregion


        #region Verify      (Signature, PublicKey, out ErrorResponse, ...)

        /// <summary>
        /// Verify one of the signatures of this message.
        /// A failed verification is not an exception: It is the expected
        /// outcome of checking untrusted data.
        /// </summary>
        /// <param name="Signature">One of the signatures of this message.</param>
        /// <param name="PublicKey">A public key.</param>
        /// <param name="ErrorResponse">The reason why the verification failed.</param>
        /// <param name="ExternalAAD">Optional externally supplied data that was signed along with the payload.</param>
        /// <param name="DetachedPayload">The payload, when this message carries a detached one.</param>
        /// <param name="ExpectedAlgorithm">The signature algorithm the caller expects, required whenever the signature states its algorithm within its unprotected header bucket only.</param>
        public Boolean Verify(COSESignature                     Signature,
                              AsymmetricKeyParameter            PublicKey,
                              [NotNullWhen(false)] out String?  ErrorResponse,
                              Byte[]?                           ExternalAAD         = null,
                              Byte[]?                           DetachedPayload     = null,
                              COSEAlgorithm?                    ExpectedAlgorithm   = null)
        {

            Byte[]? toBeSigned = null;

            return TryPrepare(Signature, DetachedPayload, out var payload, out ErrorResponse) &&
                   VerifyPrepared(Signature, payload, ExternalAAD, ExpectedAlgorithm, PublicKey, ref toBeSigned, out ErrorResponse);

        }

        #endregion

        #region Verify      (Signature, Key,       out ErrorResponse, ...)

        /// <summary>
        /// Verify one of the signatures of this message with the given COSE
        /// key, within the key's own restrictions: it must be allowed to
        /// verify, and its algorithm, when it names one, is the expected one.
        /// </summary>
        /// <param name="Signature">One of the signatures of this message.</param>
        /// <param name="Key">A COSE key holding public (or private) key material.</param>
        /// <param name="ErrorResponse">The reason why the verification failed.</param>
        /// <param name="ExternalAAD">Optional externally supplied data that was signed along with the payload.</param>
        /// <param name="DetachedPayload">The payload, when this message carries a detached one.</param>
        /// <param name="ExpectedAlgorithm">The signature algorithm the caller expects, instead of the one the key names.</param>
        public Boolean Verify(COSESignature                     Signature,
                              COSEKey                           Key,
                              [NotNullWhen(false)] out String?  ErrorResponse,
                              Byte[]?                           ExternalAAD         = null,
                              Byte[]?                           DetachedPayload     = null,
                              COSEAlgorithm?                    ExpectedAlgorithm   = null)
        {

            Byte[]? toBeSigned = null;

            return TryPrepare(Signature, DetachedPayload, out var payload, out ErrorResponse) &&
                   VerifyPrepared(Signature, payload, ExternalAAD, ExpectedAlgorithm, Key, ref toBeSigned, out ErrorResponse);

        }

        #endregion

        #region TryVerifyAny(PublicKey, out Signature, out ErrorResponse, ...)

        /// <summary>
        /// Find a signature of this message that the given public key
        /// verifies, e.g. in order to answer "did this party sign this?"
        /// without knowing which of the signatures is theirs.
        /// </summary>
        /// <param name="PublicKey">A public key.</param>
        /// <param name="Signature">The signature the given key verifies.</param>
        /// <param name="ErrorResponse">The reason why none of the signatures verified.</param>
        /// <param name="ExternalAAD">Optional externally supplied data that was signed along with the payload.</param>
        /// <param name="DetachedPayload">The payload, when this message carries a detached one.</param>
        public Boolean TryVerifyAny(AsymmetricKeyParameter                 PublicKey,
                                    [NotNullWhen(true)]  out COSESignature?  Signature,
                                    [NotNullWhen(false)] out String?         ErrorResponse,
                                    Byte[]?                                  ExternalAAD       = null,
                                    Byte[]?                                  DetachedPayload   = null)
        {

            foreach (var signature in signatures)
            {

                if (Verify(signature,
                           PublicKey,
                           out _,
                           ExternalAAD,
                           DetachedPayload))
                {
                    Signature      = signature;
                    ErrorResponse  = null;
                    return true;
                }

            }

            Signature      = null;
            ErrorResponse  = $"None of the {signatures.Length} signature(s) of this COSE_Sign message was verified by the given key!";
            return false;

        }

        #endregion

        #region TryVerifyAny(Key,       out Signature, out ErrorResponse, ...)

        /// <summary>
        /// Find the first signature, in wire order, that the given COSE key
        /// verifies within its own restrictions.
        /// </summary>
        /// <param name="Key">A COSE key holding public (or private) key material.</param>
        /// <param name="Signature">The signature the given key verifies.</param>
        /// <param name="ErrorResponse">The reason why none of the signatures verified.</param>
        /// <param name="ExternalAAD">Optional externally supplied data that was signed along with the payload.</param>
        /// <param name="DetachedPayload">The payload, when this message carries a detached one.</param>
        /// <param name="ExpectedAlgorithm">The signature algorithm the caller expects, instead of the one the key names.</param>
        public Boolean TryVerifyAny(COSEKey                                  Key,
                                    [NotNullWhen(true)]  out COSESignature?  Signature,
                                    [NotNullWhen(false)] out String?         ErrorResponse,
                                    Byte[]?                                  ExternalAAD         = null,
                                    Byte[]?                                  DetachedPayload     = null,
                                    COSEAlgorithm?                           ExpectedAlgorithm   = null)
        {

            foreach (var signature in signatures)
            {

                if (Verify(signature,
                           Key,
                           out _,
                           ExternalAAD,
                           DetachedPayload,
                           ExpectedAlgorithm))
                {
                    Signature      = signature;
                    ErrorResponse  = null;
                    return true;
                }

            }

            Signature      = null;
            ErrorResponse  = $"None of the {signatures.Length} signature(s) of this COSE_Sign message was verified by the given key!";
            return false;

        }

        #endregion


        #region VerifySignatures(Keys, ...)

        /// <summary>
        /// Check every signature against every given key, in wire order and in
        /// the order of the keys. Aliases of one key keep their own results:
        /// use VerifyThreshold to count distinct signers. The result holds no
        /// key material.
        /// Throws a COSEException when the signatures times the keys exceed
        /// MaxVerificationPairs, before any cryptographic work.
        /// </summary>
        /// <param name="Keys">The COSE keys to try.</param>
        /// <param name="ExternalAAD">Optional externally supplied data, shared by all signatures.</param>
        /// <param name="ExternalAADForSignature">Optional externally supplied data per signature and its index in wire order, instead of ExternalAAD.</param>
        /// <param name="DetachedPayload">The payload, when this message carries a detached one.</param>
        /// <param name="ExpectedAlgorithm">The signature algorithm the caller expects, instead of the one each key names.</param>
        /// <param name="MaxVerificationPairs">The maximum number of signatures times keys. Default: 4,096.</param>
        public IReadOnlyList<COSESignatureVerification> VerifySignatures(IReadOnlyList<COSEKey>                  Keys,
                                                                         Byte[]?                                 ExternalAAD               = null,
                                                                         Func<COSESignature, Int32, Byte[]?>?    ExternalAADForSignature   = null,
                                                                         Byte[]?                                 DetachedPayload           = null,
                                                                         COSEAlgorithm?                          ExpectedAlgorithm         = null,
                                                                         Int64                                   MaxVerificationPairs      = DefaultMaxVerificationPairs)
        {

            if (!WithinPairBudget(Keys, MaxVerificationPairs, out var errorResponse))
                throw new COSEException(errorResponse);

            var rows = new List<COSESignatureVerification>(signatures.Length);

            for (var signatureIndex = 0; signatureIndex < signatures.Length; signatureIndex++)
            {

                var signature   = signatures[signatureIndex];
                var aad         = ExternalAADForSignature is not null
                                      ? ExternalAADForSignature(signature, signatureIndex)
                                      : ExternalAAD;
                var prepared    = TryPrepare(signature, DetachedPayload, out var payload, out var prepareError);
                var results     = new List<COSEKeyVerification>(Keys.Count);
                Byte[]? toBeSigned = null;

                for (var keyIndex = 0; keyIndex < Keys.Count; keyIndex++)
                {

                    String? keyError = prepareError;

                    var verified = prepared &&
                                   VerifyPrepared(signature, payload!, aad, ExpectedAlgorithm, Keys[keyIndex], ref toBeSigned, out keyError);

                    results.Add(new COSEKeyVerification(keyIndex, verified, verified ? null : keyError));

                }

                rows.Add(new COSESignatureVerification(signatureIndex, results));

            }

            return rows;

        }

        #endregion

        #region VerifyAll      (Keys, out ErrorResponse, ...)

        /// <summary>
        /// Require exactly one valid signature per given key, in any order.
        /// Missing, extra or repeated signers fail this check.
        /// </summary>
        /// <param name="Keys">The COSE keys of all expected signers.</param>
        /// <param name="ErrorResponse">The reason why the check failed.</param>
        /// <param name="ExternalAAD">Optional externally supplied data, shared by all signatures.</param>
        /// <param name="ExternalAADForSignature">Optional externally supplied data per signature and its index in wire order, instead of ExternalAAD.</param>
        /// <param name="DetachedPayload">The payload, when this message carries a detached one.</param>
        /// <param name="ExpectedAlgorithm">The signature algorithm the caller expects, instead of the one each key names.</param>
        /// <param name="MaxVerificationPairs">The maximum number of signatures times keys. Default: 4,096.</param>
        public Boolean VerifyAll(IReadOnlyList<COSEKey>                  Keys,
                                 [NotNullWhen(false)] out String?        ErrorResponse,
                                 Byte[]?                                 ExternalAAD               = null,
                                 Func<COSESignature, Int32, Byte[]?>?    ExternalAADForSignature   = null,
                                 Byte[]?                                 DetachedPayload           = null,
                                 COSEAlgorithm?                          ExpectedAlgorithm         = null,
                                 Int64                                   MaxVerificationPairs      = DefaultMaxVerificationPairs)
        {

            if (Keys.Count != signatures.Length)
            {
                ErrorResponse = "Expected exactly one signature per supplied key!";
                return false;
            }

            return VerifyThreshold(Keys,
                                   Keys.Count,
                                   out ErrorResponse,
                                   ExternalAAD,
                                   ExternalAADForSignature,
                                   DetachedPayload,
                                   ExpectedAlgorithm,
                                   MaxVerificationPairs);

        }

        #endregion

        #region VerifyThreshold(Keys, Threshold, out ErrorResponse, ...)

        /// <summary>
        /// Require at least Threshold distinct public keys to verify distinct
        /// signatures. Extra signatures may fail. Neither their order nor a
        /// key identifier establishes who signed: aliases of the same public
        /// key, each with its own restrictions, count once, a symmetric key
        /// never, and repeated signature bytes only once.
        /// </summary>
        /// <param name="Keys">The COSE keys of the possible signers.</param>
        /// <param name="Threshold">How many distinct signers are required.</param>
        /// <param name="ErrorResponse">The reason why the check failed.</param>
        /// <param name="ExternalAAD">Optional externally supplied data, shared by all signatures.</param>
        /// <param name="ExternalAADForSignature">Optional externally supplied data per signature and its index in wire order, instead of ExternalAAD.</param>
        /// <param name="DetachedPayload">The payload, when this message carries a detached one.</param>
        /// <param name="ExpectedAlgorithm">The signature algorithm the caller expects, instead of the one each key names.</param>
        /// <param name="MaxVerificationPairs">The maximum number of signatures times keys. Default: 4,096.</param>
        public Boolean VerifyThreshold(IReadOnlyList<COSEKey>                  Keys,
                                       Int32                                   Threshold,
                                       [NotNullWhen(false)] out String?        ErrorResponse,
                                       Byte[]?                                 ExternalAAD               = null,
                                       Func<COSESignature, Int32, Byte[]?>?    ExternalAADForSignature   = null,
                                       Byte[]?                                 DetachedPayload           = null,
                                       COSEAlgorithm?                          ExpectedAlgorithm         = null,
                                       Int64                                   MaxVerificationPairs      = DefaultMaxVerificationPairs)
        {

            if (Threshold < 1)
            {
                ErrorResponse = "The signature threshold must be a positive integer!";
                return false;
            }

            if (Threshold > Keys.Count || Threshold > signatures.Length)
            {
                ErrorResponse = "The signature threshold exceeds the available keys or signatures!";
                return false;
            }

            if (!WithinPairBudget(Keys, MaxVerificationPairs, out ErrorResponse))
                return false;

            // Group the keys by their public material, keeping every alias
            // with its own algorithm and key_ops restrictions.
            var candidates = new List<(String Thumbprint, List<COSEKey> Aliases)>();

            foreach (var key in Keys)
            {

                if (key.KeyType == COSEKeyType.Symmetric)
                    continue;

                String thumbprint;

                try
                {
                    thumbprint = Convert.ToHexString(key.Thumbprint());
                }
                catch (COSEException)
                {
                    // A key without a usable public thumbprint cannot count.
                    continue;
                }

                var index = candidates.FindIndex(candidate => candidate.Thumbprint == thumbprint);

                if (index < 0)
                    candidates.Add((thumbprint, [ key ]));
                else
                    candidates[index].Aliases.Add(key);

            }

            if (Threshold > candidates.Count)
            {
                ErrorResponse = "Too few distinct public keys for the signature threshold!";
                return false;
            }

            var counted            = new HashSet<String>();
            var countedSignatures  = new HashSet<String>();

            for (var signatureIndex = 0; signatureIndex < signatures.Length; signatureIndex++)
            {

                var signature    = signatures[signatureIndex];
                var fingerprint  = Convert.ToHexString(signature.Signature);

                if (countedSignatures.Contains(fingerprint))
                    continue;

                var aad          = ExternalAADForSignature is not null
                                       ? ExternalAADForSignature(signature, signatureIndex)
                                       : ExternalAAD;

                if (!TryPrepare(signature, DetachedPayload, out var payload, out _))
                    continue;

                Byte[]? toBeSigned = null;

                foreach (var (thumbprint, aliases) in candidates)
                {

                    if (counted.Contains(thumbprint))
                        continue;

                    var verified = false;

                    foreach (var alias in aliases)
                    {
                        if (VerifyPrepared(signature, payload, aad, ExpectedAlgorithm, alias, ref toBeSigned, out _))
                        {
                            verified = true;
                            break;
                        }
                    }

                    if (!verified)
                        continue;

                    counted.          Add(thumbprint);
                    countedSignatures.Add(fingerprint);

                    if (counted.Count == Threshold)
                    {
                        ErrorResponse = null;
                        return true;
                    }

                    break;

                }

            }

            ErrorResponse = $"Only {counted.Count} distinct signers verified, need {Threshold}!";
            return false;

        }

        #endregion


        #region (private) WithinPairBudget(Keys, MaxVerificationPairs, out ErrorResponse)

        /// <summary>
        /// The default maximum number of signatures times keys of a single
        /// multi-key verification.
        /// </summary>
        public const Int64 DefaultMaxVerificationPairs = 4096;

        private Boolean WithinPairBudget(IReadOnlyList<COSEKey>            Keys,
                                         Int64                             MaxVerificationPairs,
                                         [NotNullWhen(false)] out String?  ErrorResponse)
        {

            ErrorResponse = MaxVerificationPairs < 0
                                ? "MaxVerificationPairs must not be negative!"
                                : (Int64) signatures.Length * Keys.Count > MaxVerificationPairs
                                      ? "The number of signature and key pairs exceeds MaxVerificationPairs!"
                                      : null;

            return ErrorResponse is null;

        }

        #endregion

        #region (private) TryPrepare(Signature, DetachedPayload, out Payload, out ErrorResponse)

        /// <summary>
        /// The checks that depend on the signature but not on the key: that
        /// it belongs to this message, the critical header parameters of the
        /// body and of the signature, and the payload.
        /// </summary>
        private Boolean TryPrepare(COSESignature                     Signature,
                                   Byte[]?                           DetachedPayload,
                                   [NotNullWhen(true)]  out Byte[]?  Payload,
                                   [NotNullWhen(false)] out String?  ErrorResponse)
        {

            Payload = null;

            if (!signatures.Any(signature => ReferenceEquals(signature, Signature)))
            {
                ErrorResponse = "The given signature is not one of the signatures of this COSE_Sign message!";
                return false;
            }

            if (!COSEHeaders.VerifyCriticalHeaderParameters(ProtectedHeader,
                                                            UnprotectedHeader,
                                                            out ErrorResponse))
            {
                return false;
            }

            if (!COSEHeaders.VerifyCriticalHeaderParameters(Signature.ProtectedHeader,
                                                            Signature.UnprotectedHeader,
                                                            out ErrorResponse))
            {
                return false;
            }

            return TryGetPayload(DetachedPayload, out Payload, out ErrorResponse);

        }

        #endregion

        #region (private) VerifyPrepared(Signature, Payload, ExternalAAD, ExpectedAlgorithm, Key,       ref SigStructure, out ErrorResponse)

        private Boolean VerifyPrepared(COSESignature                     Signature,
                                       Byte[]                            Payload,
                                       Byte[]?                           ExternalAAD,
                                       COSEAlgorithm?                    ExpectedAlgorithm,
                                       COSEKey                           Key,
                                       ref Byte[]?                       SigStructure,
                                       [NotNullWhen(false)] out String?  ErrorResponse)
        {

            var expected = ExpectedAlgorithm ?? Key.Algorithm;

            // The key's own restrictions, independently of what the
            // signature states [RFC 9052, Section 7.1].
            try
            {

                Key.RequireOperation(COSEKeyOperation.Verify);

                if ((expected ?? Signature.ProtectedHeader.Algorithm) is COSEAlgorithm algorithm)
                {

                    if (!algorithm.IsSupportedForSigning)
                        throw new COSEException($"'{algorithm.Name}' is not a signature algorithm!");

                    Key.RequireAlgorithm(algorithm);

                }

            }
            catch (COSEException e)
            {
                ErrorResponse = e.Message;
                return false;
            }

            if (!Key.TryToPublicKey(out var publicKey, out ErrorResponse))
                return false;

            return VerifyPrepared(Signature, Payload, ExternalAAD, expected, publicKey, ref SigStructure, out ErrorResponse);

        }

        #endregion

        #region (private) VerifyPrepared(Signature, Payload, ExternalAAD, ExpectedAlgorithm, PublicKey, ref SigStructure, out ErrorResponse)

        private Boolean VerifyPrepared(COSESignature                     Signature,
                                       Byte[]                            Payload,
                                       Byte[]?                           ExternalAAD,
                                       COSEAlgorithm?                    ExpectedAlgorithm,
                                       AsymmetricKeyParameter            PublicKey,
                                       ref Byte[]?                       SigStructure,
                                       [NotNullWhen(false)] out String?  ErrorResponse)
        {

            var algorithm = ExpectedAlgorithm ?? Signature.ProtectedHeader.Algorithm;

            if (!algorithm.HasValue)
            {

                ErrorResponse = Signature.UnprotectedHeader.Algorithm.HasValue
                                    ? $"This signature states its algorithm '{Signature.UnprotectedHeader.Algorithm.Value.Name}' within the unprotected header bucket only, where it is not covered by the signature: Pass the expected algorithm explicitly in order to accept it!"
                                    :  "This signature does not state its algorithm: Pass the expected algorithm explicitly!";

                return false;

            }

            var statedAlgorithm = Signature.Algorithm;

            if (statedAlgorithm.HasValue &&
                statedAlgorithm.Value != algorithm.Value)
            {
                ErrorResponse = $"This signature was created with the algorithm '{statedAlgorithm.Value.Name}', but the algorithm '{algorithm.Value.Name}' was expected!";
                return false;
            }

            if (!Signature.ProtectedHeader.  PermitsAlgorithm(algorithm.Value) ||
                !Signature.UnprotectedHeader.PermitsAlgorithm(algorithm.Value))
            {
                ErrorResponse = "This signature has a conflicting or unsupported alg header!";
                return false;
            }

            // Sig_structure does not depend on the key: encoded once per signature.
            SigStructure ??= ToBeSigned(ProtectedHeaderBytes, Signature.ProtectedHeaderBytes, Payload, ExternalAAD);

            return algorithm.Value.Verify(
                       SigStructure,
                       Signature.Signature,
                       PublicKey,
                       out ErrorResponse
                   );

        }

        #endregion


        #region (static) Parse   (CBOR)

        /// <summary>
        /// Parse the given CBOR value as a COSE_Sign message.
        /// </summary>
        /// <param name="CBOR">A CBOR representation of a COSE_Sign message.</param>
        /// <param name="Limits">Optional parse limits, COSEParseLimits.Default when omitted.</param>
        public static COSESign Parse(CBORValue CBOR,
                                     COSEParseLimits? Limits = null)
        {

            if (COSEParseLimits.TryInspect(CBOR, Limits, out var errorResponse, out var cause) &&
                TryParseWithin(CBOR, Limits ?? COSEParseLimits.Default, out var sign, out errorResponse, out cause))
            {
                return sign;
            }

            throw COSECodec.Failure(errorResponse, cause);

        }

        #endregion

        #region (static) Parse   (Data)

        /// <summary>
        /// Parse the given CBOR data as a COSE_Sign message.
        /// </summary>
        /// <param name="Data">The encoded CBOR data of a COSE_Sign message.</param>
        /// <param name="Limits">Optional parse limits, COSEParseLimits.Default when omitted.</param>
        public static COSESign Parse(ReadOnlySpan<Byte> Data,
                                     COSEParseLimits? Limits = null)
        {

            if (COSEParseLimits.TryRead(Data, Limits, out var cbor, out var errorResponse, out var cause) &&
                TryParseWithin(cbor, Limits ?? COSEParseLimits.Default, out var sign, out errorResponse, out cause))
            {
                return sign;
            }

            throw COSECodec.Failure(errorResponse, cause);

        }

        #endregion

        #region (static) TryParse(Data, out Sign, out ErrorResponse)

        /// <summary>
        /// Try to parse the given CBOR data as a COSE_Sign message.
        /// </summary>
        /// <param name="Data">The encoded CBOR data of a COSE_Sign message.</param>
        /// <param name="Sign">The parsed COSE_Sign message.</param>
        /// <param name="ErrorResponse">An optional error response.</param>
        /// <param name="Limits">Optional parse limits, COSEParseLimits.Default when omitted.</param>
        public static Boolean TryParse(ReadOnlySpan<Byte>                  Data,
                                       [NotNullWhen(true)]  out COSESign?  Sign,
                                       [NotNullWhen(false)] out String?    ErrorResponse,
                                       COSEParseLimits?                    Limits   = null)
        {

            if (!COSEParseLimits.TryRead(Data, Limits, out var cbor, out ErrorResponse, out _))
            {
                Sign = null;
                return false;
            }

            return TryParseWithin(cbor, Limits ?? COSEParseLimits.Default, out Sign, out ErrorResponse, out _);

        }

        #endregion

        #region (static) TryParse(CBOR, out Sign, out ErrorResponse)

        /// <summary>
        /// Try to parse the given CBOR value as a COSE_Sign message.
        /// Both the tagged and the untagged form are accepted; which one it
        /// was is remembered, as the CBOR tag is not covered by any signature
        /// but is part of the bytes on the wire.
        /// </summary>
        /// <param name="CBOR">A CBOR representation of a COSE_Sign message.</param>
        /// <param name="Sign">The parsed COSE_Sign message.</param>
        /// <param name="ErrorResponse">An optional error response.</param>
        /// <param name="Limits">Optional parse limits, COSEParseLimits.Default when omitted.</param>
        public static Boolean TryParse(CBORValue                           CBOR,
                                       [NotNullWhen(true)]  out COSESign?  Sign,
                                       [NotNullWhen(false)] out String?    ErrorResponse,
                                       COSEParseLimits?                    Limits   = null)
        {

            if (!COSEParseLimits.TryInspect(CBOR, Limits, out ErrorResponse, out _))
            {
                Sign = null;
                return false;
            }

            return TryParseWithin(CBOR, Limits ?? COSEParseLimits.Default, out Sign, out ErrorResponse, out _);

        }

        #endregion

        #region (private static) TryParseWithin(CBOR, Limits, out Sign, out ErrorResponse)

        private static Boolean TryParseWithin(CBORValue                           CBOR,
                                              COSEParseLimits                     Limits,
                                              [NotNullWhen(true)]  out COSESign?  Sign,
                                              [NotNullWhen(false)] out String?    ErrorResponse,
                                              out CBORException?                  Cause)
        {

            Cause = null;

            Sign = null;

            var isTagged  = false;
            var message   = CBOR;

            if (message.Kind == CBORValueKind.Tagged)
            {

                if (message.Tag != CBORTag.COSESign)
                {
                    ErrorResponse = $"A COSE_Sign message must be tagged with CBOR tag {CBORTag.COSESign.Value}, but was tagged with CBOR tag {message.Tag.Value}!";
                    return false;
                }

                isTagged  = true;
                message   = message.UntaggedValue;

            }

            if (message.Kind != CBORValueKind.Array)
            {
                ErrorResponse = $"A COSE_Sign message must be a CBOR array, but was a CBOR {message.Kind}!";
                return false;
            }

            if (message.Count != 4)
            {
                ErrorResponse = $"A COSE_Sign message must be a CBOR array of 4 elements, but had {message.Count} element(s)!";
                return false;
            }

            var items = message.AsArray();

            if (!items[0].TryGetBytes(out var protectedHeaderBytes))
            {
                ErrorResponse = "The protected header bucket of a COSE_Sign message must be a byte string!";
                return false;
            }

            if (!COSEHeaders.TryParse(items[1], out var unprotectedHeader, out ErrorResponse))
                return false;

            Byte[]? payload = null;

            if (items[2].Kind != CBORValueKind.Null &&
                !items[2].TryGetBytes(out payload))
            {
                ErrorResponse = "The payload of a COSE_Sign message must be a byte string, or null when it is detached!";
                return false;
            }

            if (items[3].Kind != CBORValueKind.Array)
            {
                ErrorResponse = "The signatures of a COSE_Sign message must be a CBOR array!";
                return false;
            }

            if (COSEParseLimits.Exceeded(items[3].Count, Limits.MaxSignatures, "signature count", out ErrorResponse))
                return false;

            var signatures = new List<COSESignature>();

            foreach (var item in items[3].AsArray())
            {

                if (!COSESignature.TryParse(item, out var signature, out ErrorResponse, out Cause))
                    return false;

                signatures.Add(signature);

            }

            try
            {

                Sign = new COSESign(
                           protectedHeaderBytes,
                           unprotectedHeader,
                           payload,
                           signatures,
                           isTagged
                       );

                ErrorResponse = null;
                return true;

            }
            catch (Exception e)
            {
                ErrorResponse = e.Message;
                Cause         = COSECodec.CauseOf(e);
                return false;
            }

        }

        #endregion


        #region ToCBOR()

        /// <summary>
        /// Return a CBOR representation of this COSE_Sign message.
        /// </summary>
        public CBORValue ToCBOR()
        {

            var message = CBORValue.FromArray(
                              CBORValue.FromBytes(ProtectedHeaderBytes),
                              UnprotectedHeader.ToCBOR(),
                              Payload is not null
                                  ? CBORValue.FromBytes(Payload)
                                  : CBORValue.Null,
                              CBORValue.FromArray(signatures.Select(static signature => signature.ToCBOR()))
                          );

            return IsTagged
                       ? message.WithTag(CBORTag.COSESign)
                       : message;

        }

        #endregion

        #region ToByteArray(Options = null)

        /// <summary>
        /// Return the CBOR encoding of this COSE_Sign message.
        /// </summary>
        /// <param name="Options">Optional CBOR writer options.</param>
        public Byte[] ToByteArray(CBORWriterOptions? Options = null)

            => COSECodec.Encode(ToCBOR(), Options);

        #endregion

        #region Detach()

        /// <summary>
        /// Return a copy of this message without its payload, e.g. because
        /// the payload is transported elsewhere. All signatures stay valid:
        /// None of them ever covered the message, only the Sig_structure.
        /// </summary>
        public COSESign Detach()

            => new (ProtectedHeaderBytes,
                    UnprotectedHeader,
                    null,
                    signatures,
                    IsTagged);

        #endregion

        #region Attach(Payload)

        /// <summary>
        /// Return a copy of this message carrying the given payload, e.g. in
        /// order to archive a detached message together with the data it
        /// signs. Whether the payload actually belongs to the signatures is
        /// decided by verifying them, not by attaching it.
        /// </summary>
        /// <param name="Payload">The payload to attach.</param>
        public COSESign Attach(Byte[] Payload)

            => new (ProtectedHeaderBytes,
                    UnprotectedHeader,
                    Payload,
                    signatures,
                    IsTagged);

        #endregion

        #region (override) ToString()

        /// <summary>
        /// Return a text representation of this object.
        /// </summary>
        public override String ToString()

            => String.Concat(

                   "COSE_Sign: ",

                   IsDetached
                       ? "detached payload"
                       : $"{Payload!.Length} byte(s) of payload",

                   $", {signatures.Length} signature(s): ",

                   signatures.Select(static signature => signature.Algorithm?.Name ?? "?").
                              AggregateWith(", ")

               );

        #endregion

    }

}
