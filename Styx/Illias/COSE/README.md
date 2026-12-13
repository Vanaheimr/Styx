# Vanaheimr Styx COSE

**CBOR Object Signing and Encryption** ([RFC 9052](https://www.rfc-editor.org/rfc/rfc9052))
on top of the [Styx CBOR implementation](../CBOR/README.md), for signing
measurement data, metering records and any other CBOR payload.

Signing is what turns the [metrological value extension](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/MetrologicalCBOR/README.md)
into something a third party can check: the encoding of a reading is a pure
function of its value, scale, unit, prefix and uncertainty, so the same reading
always produces the same bytes — and therefore the same signature.

[**A signed metrological record, end to end**](https://github.com/OpenChargingTechnology/Whitepapers/blob/master/MetrologicalCBOR/tag-44252-signed-example.md)
puts all of the below to work on one charging transaction: two meter readings
with their GUM uncertainties, signed by the meter, bundled by the charging
station, countersigned by the operator — 713 bytes, every one of them verified
by a test.

## What is implemented

- **`COSESign1`** — a payload signed by a single signer (CBOR tag 18):
  sign, verify, detached payloads, external additional authenticated data,
  and the `crit` header parameter.
- **`COSESign`** / **`COSESignature`** — one payload, several signers
  (CBOR tag 98). Each signature carries its own header buckets, so every
  party signs with its own algorithm and its own key.
- **`COSEKey`** — COSE keys of key type `EC2` (RFC 9052 §7), `OKP` and `AKP`
  (RFC 9964), with conversions to and from the Bouncy Castle keys used
  elsewhere in Styx ([`Crypto.cs`](../Crypto/Crypto.cs)), and COSE Key
  Thumbprints (RFC 9679).
- **`COSEAlgorithm` / `COSECurve`** — the IANA registries, including the
  fully-specified algorithms of [RFC 9864](https://www.rfc-editor.org/rfc/rfc9864)
  and the brainpool curves registered by ISO/IEC 18013-5.

| Algorithm | Id | Curve | Digest |
|-----------|---:|-------|--------|
| `ES256` / `ES384` / `ES512` | −7 / −35 / −36 | any (deprecated by RFC 9864) | SHA-256 / 384 / 512 |
| `ESP256` / `ESP384` / `ESP512` | −9 / −51 / −52 | P-256 / P-384 / P-521 | SHA-256 / 384 / 512 |
| `ESB256` / `ESB320` / `ESB384` / `ESB512` | −265 / −266 / −267 / −268 | brainpoolP256r1 / P320r1 / P384r1 / P512r1 | SHA-256 / 384 / 384 / 512 |
| `ES256K` | −47 | secp256k1 | SHA-256 |
| `Ed25519` / `Ed448` | −19 / −53 | Ed25519 / Ed448 | *(none — pure)* |
| `ML-DSA-44` / `-65` / `-87` | −48 / −49 / −50 | *(none — an algorithm key pair)* | *(none — pure)* |
| `HMAC 256/64` / `256/256` / `384/384` / `512/512` | 4 / 5 / 6 / 7 | *(none — a shared secret)* | SHA-256 / 256 / 384 / 512 |
| `A128GCM` / `A192GCM` / `A256GCM` | 1 / 2 / 3 | *(none — a shared secret)* | *(none — an AEAD)* |
| `ChaCha20/Poly1305` | 24 | *(none — a shared secret)* | *(none — an AEAD)* |
| `A128KW` / `A192KW` / `A256KW` / `direct` | −3 / −4 / −5 / −6 | *(none — recipient algorithms)* | *(none)* |
| `ECDH-ES + HKDF-256` / `+ HKDF-512` | −25 / −26 | any EC2 curve, X25519, X448 | HKDF-SHA-256 / 512 |
| `ECDH-ES + A128KW` / `+ A192KW` / `+ A256KW` | −29 / −30 / −31 | any EC2 curve, X25519, X448 | HKDF-SHA-256 |

- **Countersignatures** ([RFC 9338](https://www.rfc-editor.org/rfc/rfc9338),
  header parameter 11) on a `COSE_Sign1` — a signature *of a signature*. The
  deprecated `counter signature` of RFC 8152 (header parameter 7) is read and
  verified as well, but never written.
- **X.509 certificate chains** ([RFC 9360](https://www.rfc-editor.org/rfc/rfc9360)) —
  `x5chain` and `x5t`, validated against configured trust anchors. An
  `id-RSASSA-PSS` key whose parameters name a hash verifies only the PS* those
  parameters describe, as Section 3.3 of
  [RFC 4055](https://www.rfc-editor.org/rfc/rfc4055#section-3.3) requires. Its
  salt length is a floor. The scheme is enforced as well: under such a key,
  with or without parameters, nothing but RSASSA-PSS verifies. The same holds
  for the certificates an authority with such a key signs, in the chain or as
  the trust anchor: RSASSA-PSS only, and with parameters that match the key's,
  the salt length again a floor.
  A certificate signed with RSASSA-PKCS1-v1_5 must carry a NULL or nothing
  beside its signature algorithm, as Section 5 of RFC 4055 requires.
- **`COSEMac0` / `COSEMac`** — a payload authenticated with a shared key
  (CBOR tags 17 and 97), with the HMAC algorithms of
  [RFC 9053 §3.1](https://www.rfc-editor.org/rfc/rfc9053#section-3.1). Not a
  small signature — see below.
- **`COSEEncrypt0` / `COSEEncrypt`** — content encrypted with AES-GCM or
  ChaCha20/Poly1305 (CBOR tags 16 and 96).
- **`COSERecipient`** — how a content key reaches a party: `direct`, AES key
  wrap ([RFC 3394](https://www.rfc-editor.org/rfc/rfc3394)), and ECDH-ES with
  HKDF ([RFC 9053 §6.3](https://www.rfc-editor.org/rfc/rfc9053#section-6.3)),
  directly or with key wrap. This is what the enveloped forms have and the
  bare ones do not.

### Message authentication is not signing

`COSEMac0` is the structural twin of `COSESign1`: four elements in the same
order, CBOR tag 17 against 18, and a `MAC_structure` differing from the
`Sig_structure` in one string — `"MAC0"` where the other says `"Signature1"`.
Everything the signature code learned applies unchanged: the protected bucket
kept verbatim, the CBOR tag not covered, detached payloads, external additional
authenticated data.

**What is not the same is what a verified message means.** A signature says
*"the holder of that private key produced this"*, to anybody who cares to check.
A tag says *"someone holding the shared key produced this"* — and only to
someone who holds that key too, because verifying one requires the very key
that creates one. Between two parties that is still useful: each knows the
other made it, having not made it themselves. Towards a third party it is worth
nothing, and a party who later denies having produced a message cannot be
contradicted with a tag.

That is why a metrological record is **signed**. The customer, the operator and
the regulator all have to be able to check a reading, and none of them may be
able to manufacture one. What a MAC buys instead is size and speed: eight bytes
and one pass of a hash, against sixty-four bytes and a curve multiplication for
the smallest signature here — or 4627 bytes post-quantum. It belongs where the
two ends of a link already share a secret and want cheap tamper detection, with
the durable evidence carried by a signature underneath.

`COSEAlgorithm.Sign(...)` refuses an HMAC algorithm by family, and
`ComputeMAC(...)` refuses a signature one, so neither can stand in for the
other by accident.

**Only HMAC.** [RFC 9053 §3.2](https://www.rfc-editor.org/rfc/rfc9053#section-3.2)
also registers AES-CBC-MAC, which is deliberately absent. Raw CBC-MAC is secure
only for messages of a *fixed* length: given the tag `T` of a one-block message
`M`, the two-block message `M ‖ (T ⊕ M)` has the very same tag — a forgery
constructed without the key. §3.2.1 says so itself and names what saves it
inside COSE, *"a specific encoding structure that includes lengths"*: its safety
there rests on the `MAC_structure`, not on the primitive. HMAC needs no such
argument. (If you read the two RFCs side by side: RFC 9052 Appendix C.6.1
describes algorithm 15 as *"AES-CMAC"*, while RFC 9053 §3.2 states outright that
AES-CBC-MAC **is not** AES-CMAC. The identifier is CBC-MAC; the prose of the
other RFC is wrong.)

**Three details that are easy to get backwards.** Truncation applies to the
*output* and never to the key — `HMAC 256/64` is the leftmost eight bytes of the
full HMAC-SHA-256, and an implementation shortening the key instead would verify
its own tags perfectly and nobody else's. The comparison is *constant time*
(`CryptographicOperations.FixedTimeEquals`), which is a requirement a MAC has
and a signature does not: an early-returning compare tells an attacker how many
leading bytes of a guessed tag were right. And a key issued for `HMAC 256/256`
is not talked into producing a 64-bit tag, which would be a downgrade its holder
never agreed to.

**The symmetric key** is key type 4 [[RFC 9053 §7.3](https://www.rfc-editor.org/rfc/rfc9053#section-7.3)],
carrying its value under label `−1` — that label now meaning a *third* thing:
the curve on an EC2 or OKP key, the public key on an algorithm key pair, the
shared secret here. `ToPublicCOSEKey()` throws on one rather than returning it
unchanged, because RFC 9053 states outright that the structure *"does not have a
form that contains only public members"* and dropping the private fields would
hand the caller the secret under a name promising the opposite. Its thumbprint
[[RFC 9679 §4.4](https://www.rfc-editor.org/rfc/rfc9679#section-4.4)] covers
`kty` and `k` and is a hash *of the secret*: §7 of that RFC warns that a
low-entropy key can be looked up in a precomputed table, so thumbprints MUST NOT
be used with passwords.

### Recipient structures, and what they cost

`COSEMac` (tag 97) and `COSEEncrypt` (tag 96) differ from their bare
counterparts in one element: a list of **recipient structures**, each
delivering the one content key to one party by a route only that party can
walk. The bare forms assume both sides already hold the key; these solve the
distribution problem inside the message.

Four routes are implemented. Two of them start from a pre-shared secret.
**`direct`** transports nothing — the recipient's key *is* the content
key, and the structure carries an empty protected bucket, an empty ciphertext
and a key identifier. That makes a one-`direct`-recipient `COSEMac` a
`COSEMac0` with ceremony, which is why the bare forms exist at all. **AES key
wrap** carries the content key encrypted under a key-encryption key; the
algorithm follows the width of the *key-encryption* key, so `A256KW` wraps a
128-bit content key perfectly well. Key wrap is deterministic — no nonce, no
salt — which is safe only because what it wraps is a uniformly random key
rather than a message.

**A recipient list costs more than bytes.** Every recipient holds the same
content key afterwards, so with more than one of them the tag stops
distinguishing them: any recipient can produce a message the others will accept
as coming from the sender. RFC 9052 §8.2 is blunt about it — a MAC *"cannot be
used to prove the identity of the sender to a third party"*.

#### Encrypting to a public key: ECDH-ES

The other two routes need no shared secret at all, only the recipient's
**public** key — the one in its certificate, say. The sender makes a key pair
for this one message (the *ephemeral* key), agrees a secret between its
private half and the recipient's public key, and sends the ephemeral public
half along in the recipient structure; the recipient agrees the same secret
from the other side. HKDF turns the secret into a key, and then either
**ECDH-ES + HKDF-256** uses it as the content key — so the message may have
only this one recipient — or **ECDH-ES + A128KW** (192, 256) wraps the content
key with it, so any number of recipients can each receive it.

```csharp
var (recipient, contentKey) = COSERecipient.ECDHDirect(theirPublicKey, ephemeralKey, COSEAlgorithm.A128GCM);

var message = COSEEncrypt.Encrypt(plaintext, contentKey, [recipient], iv);

message.Decrypt(theirPrivateKey, out var opened, out var errorResponse);
```

The ephemeral key is the caller's, like the nonce and the content key, so that
every message can be rewritten byte for byte — which is what lets the
cross-signing suite compare this implementation with COSE.TS on the bytes.
Making a fresh one per message is the caller's duty: a reused ephemeral key
gives every message to the same recipient the same key.

Three things decide whether two implementations derive the same key, and all
three live in `COSE_KDF_Context` ([RFC 9053 §5.2](https://www.rfc-editor.org/rfc/rfc9053#section-5.2)),
the info HKDF derives *for*: **`AlgorithmID` names what the key is for** — the
content algorithm when the key *is* the content key, `A128KW` when it wraps one
— and never the ECDH algorithm; **the key length is in bits**; and **the
recipient's protected bucket is part of it**, so a recipient re-read as another
variant of itself derives a different key and opens nothing. Salt and the
PartyU and PartyV information travel in the recipient's headers when a sender
wants them. `COSEKeyAgreement` holds the pieces — the shared secret, the
context, the derivation — for whoever needs to check one of them alone.

The secret of an EC2 agreement is the x coordinate, padded to the field. An
X25519 or X448 public key of small order yields an all-zero secret that anybody
can compute, and is refused.

**A recipient can be named by its certificate** rather than by a key
identifier: `CertificateThumbprint: COSECertificateHash.From(theirCertificate)`
writes it as `x5t` ([RFC 9360](https://www.rfc-editor.org/rfc/rfc9360)) into
the recipient structure. A party that rotates its key-agreement keys holds more
than one at a time, and passing its certificate to `Decrypt` or `Verify` as
`RecipientCertificate` makes recipient structures that name *another*
certificate be passed over rather than tried; one that names none is tried as
before. The thumbprint names a certificate, it does not vouch for one — that
the certificate is valid, trusted and belongs to the key in hand is the
caller's to have checked. EVQI Transport §6.8 addresses ECDH-ES recipients this
way, and COSE.TS does the same.

Not implemented: the static-static variants (ECDH-SS), in which the sender
agrees the key from a long-lived key of its own. What they add is that the
recipient learns who sent the message, and a signature inside the envelope says
that to everybody rather than to the recipient alone.

### Encryption

AES-GCM in all three key widths, or ChaCha20/Poly1305
([RFC 9053 §4.3](https://www.rfc-editor.org/rfc/rfc9053#section-4.3)); the key
says which. Three things differ from everything else in this namespace, and all
three catch people out.

**The `Enc_structure` has three elements, not four** — `[context, protected,
external_aad]`, no payload. The payload is what is being *encrypted*; the
`Enc_structure` is what is merely *authenticated* alongside it, as the AEAD's
additional data.

**The authentication tag is not a field.** The AEAD's 16-byte tag is appended
to the ciphertext and travels inside the same byte string.

**The nonce is public and must never repeat.** It travels in the `iv` header
parameter in the clear, which is fine; using one twice with the same key is
not. GCM fails catastrophically on nonce reuse — two messages under one nonce
leak the XOR of their plaintexts *and* the authentication subkey, which lets an
attacker forge afterwards. There is no default and there will not be one: only
the caller knows which nonces it has spent.

And an encrypted message says nothing about *who* sent it. AEAD integrity means
"whoever holds this key wrote this"; RFC 9052 §8.3 calls it *"either no or very
limited data origination"*. A signed payload inside an encrypted envelope is
how one gets both, and COSE nests, so both can travel at once.

**ChaCha20/Poly1305 is there for hardware without AES instructions.** A charging
station's controller often has none, and a software AES there is slow or leaks
its key through cache timing; ChaCha20 is additions, rotations and XORs,
constant-time by construction. EVQI Transport §7.2 names it beside AES-GCM.
Within COSE it is shaped like `A256GCM` on purpose — one 256-bit key, a 96-bit
nonce, the 128-bit tag appended — so the nonce rule above applies unchanged. It
is computed by Bouncy Castle rather than by `System.Security.Cryptography`,
whose `ChaCha20Poly1305` exists only where the platform provides it. Pinned
against RFC 8439 §2.8.2 and the COSE working group's two ChaCha20/Poly1305
examples, `Enc_structure` included — the same values COSE.TS is held to.

Not implemented: AES-CCM — eight registered variants of nonce and tag width for
a constrained-radio world this library does not serve.

### The two pure families

EdDSA ([RFC 8032](https://www.rfc-editor.org/rfc/rfc8032)) and ML-DSA
([FIPS 204](https://doi.org/10.6028/NIST.FIPS.204), registered for COSE by
[RFC 9964](https://www.rfc-editor.org/rfc/rfc9964)) sign the `Sig_structure`
**itself** rather than a digest of it. Handing a pure signer a hash yields a
signature that is valid for that hash and that nobody else will ever accept, so
the family is a property of the algorithm here rather than an afterthought.

Their key types are not merely two more shapes either. An EdDSA public key is
the whole of `x` and has no `y`; an ML-DSA key belongs to an algorithm rather
than to a curve, and there the labels shift underfoot — `−1` is the public key
and `−2` the private one, where an EC2 or OKP key has the curve and the x
coordinate. `COSEKey` therefore establishes the key type before it reads
anything else, because a parser that switched on the label alone would read a
1312-byte ML-DSA public key as a curve identifier and report nothing wrong at
all. Its `priv` is the **32-byte seed** rather than the expanded secret key —
which keeps a private ML-DSA-87 key at 32 bytes instead of 4896 — and its
thumbprint covers `alg`, unlike every other key type, because an ML-DSA public
key does not say which parameter set produced it.

And the size is the point rather than the drawback. An ML-DSA-87 signature is
4627 bytes over a metrological reading of about thirty, which is precisely the
case where carrying it in CBOR stops being a nicety: a byte string costs its
bytes and a three-byte head, while base64 within JSON would add a further third
to the largest field in the message.

Not implemented: `COSE_Countersignature0` (the abbreviated form, header
parameter 12), MAC and encryption. The CBOR tags of those structures
are defined in `CBORTag`, so they are recognized rather than silently
misread.

## Signing and verifying

```csharp
var signed    = COSESign1.Sign(payload, privateKey, COSEAlgorithm.ES256, keyIdentifier);
var bytes     = signed.ToByteArray();

var message   = COSESign1.Parse(bytes);
var verified  = message.Verify(publicKey, out var errorResponse);
```

A failed verification is not an exception — it is the expected outcome of
checking untrusted data, and `errorResponse` says why.

ECDSA signatures on P-256, P-384 and P-521 are verified by the platform,
through `System.Security.Cryptography` (CNG on Windows, OpenSSL on Linux),
several times faster than by Bouncy Castle: a server taking change sets of
many signatures spends most of its time verifying them. The other curves,
Brainpool and secp256k1, which the platform does not provide everywhere, stay
with Bouncy Castle, and so does signing, as the platform derives no nonces as
RFC 6979 does. A test holds both ways to the same decisions.

Passing `Deterministic: true` derives the ECDSA nonce from the private key and
the message ([RFC 6979](https://www.rfc-editor.org/rfc/rfc6979)) instead of
drawing it at random. Signing the same data then yields the same bytes every
time — which makes published examples recomputable, and which matters rather
more for a device that has no dependable source of randomness, since a
repeated nonce hands over the private key. The RFC's own P-256 vectors are
reproduced by a test.

The same flag means the corresponding thing to the other two families.
**EdDSA ignores it, because it has nothing to draw**: RFC 8032 derives the
nonce from the key and the message and offers no alternative, which is why its
published vectors are reproduced rather than merely verified. **ML-DSA takes
the deterministic variant of FIPS 204**, where the per-signature randomness is
32 zero bytes instead of drawn; RFC 9964 declines to choose between the two,
and the choice is what decides whether two implementations can be compared byte
for byte or only asked whether each accepts the other's signature.

Whenever the signing key does not live in this process — a meter, a smart card,
a hardware security module — `ToBeSigned()` hands out exactly the byte string
that has to be signed:

```csharp
var toBeSigned = COSESign1.ToBeSigned(protectedHeaderBytes, payload);
```

## The compact form: only the sender travels

For a protocol that already agrees on its algorithm — every request and
response of one profile — the algorithm does not belong in the message. It is
a property of the key, and the key is found from the key identifier:

```csharp
var signed    = COSESign1.SignWithApplicationAlgorithm(body, privateKey, COSEAlgorithm.ES256, senderId);

var received  = COSESign1.Parse(bytes);
var senderKey = keyStore[received.KeyIdentifier];       // carries its own alg
received.Verify(senderKey, out var errorResponse);
```

That leaves the protected bucket empty, and the whole framing costs
**9 bytes plus the key identifier** — 17 bytes with an 8-byte one — on top of
the payload and the signature:

```
D2                    tag 18                       1  (droppable when the context says so)
84                    array(4)                     1
40                    protected = h''              1
A1 04 48 <8 bytes>    {4: kid}                    11
54 <20 bytes>         payload                      1 + payload
58 40 <64 bytes>      signature                    2 + 64
```

101 bytes for a 20-byte payload, pinned by a test. Naming the algorithm in the
protected bucket costs 3 more; dropping the tag saves 1.

Leaving it out is not only shorter but **safer than the obvious alternative**:
an algorithm in the *unprotected* bucket can be changed by anyone along the
way, while one that is not in the message at all cannot. The verifier uses the
algorithm it has configured, and refuses to guess when it has none. The price
is that agility becomes a property of the profile rather than of the message.

### Key identifiers that anyone can recompute

`kid` is an opaque byte string, so any sender identifier fits. There is a
standard one: the **COSE Key Thumbprint** ([RFC 9679](https://www.rfc-editor.org/rfc/rfc9679)),
a hash over exactly the required key parameters in their deterministic
encoding.

```csharp
var provisioned = COSEKey.From(publicKey, null, COSEAlgorithm.ES256).
                          WithThumbprintKeyIdentifier();   // 8 leading bytes
```

Two properties make it worth preferring over a self-chosen prefix. Everyone
holding the public key can recompute the identifier, so no registry and no
agreement beyond its length is needed. And because the thumbprint covers the
curve, a signer who changes algorithm necessarily has a different key and thus
a different identifier — an algorithm downgrade under an unchanged identity is
not expressible. Optional parameters are excluded from the computation, so the
public and the private half of one key pair share one identity.

## Several signers

`COSE_Sign` is for the case where more than one party signs one and the same
payload — the meter signs the reading, the backend counter-signs it later:

```csharp
var signed         = COSESign.Sign(payload, meterKey, COSEAlgorithm.ES256, meterKeyId);
var counterSigned  = signed.AddSignature(backendKey, COSEAlgorithm.ES384, backendKeyId);

counterSigned.Verify(counterSigned.Signatures[0], meterPublicKey,   out var error);
counterSigned.TryVerifyAny(backendPublicKey, out var signature,     out var reason);
```

The signatures are independent: each covers the body, its own header bucket
and the payload, but never another signature. Adding one therefore leaves the
existing ones byte-for-byte valid, and the second party never needs the first
party's key. A signature *over* another signature is a different mechanism —
the countersignature of RFC 9338, see below.

Its `Sig_structure` has **five** elements rather than four, with the protected
bucket of the individual signature between the body and the external data:
`["Signature", body_protected, sign_protected, external_aad, payload]`.

### Signer policies

With `COSEKey`s, each within its own `key_ops` and `alg`, a verifier states
what it requires, as Vanaheimr COSE 0.17.0 does:

```csharp
// Exactly the expected signers, one signature each, in any order.
message.VerifyAll([ meterKey, backendKey ], out var error);

// At least two distinct signers out of the given keys.
message.VerifyThreshold(boardKeys, 2, out error, ExternalAADForSignature: (signature, index) => aad[index]);

// Every signature against every key, for a report: no key material in it.
var rows = message.VerifySignatures(candidateKeys, DetachedPayload: payload);
```

- **Who signed is decided by the key, not the wire.** Neither the order of the
  signatures nor a `kid` counts. Aliases of one public key, each with its own
  restrictions, count once. A symmetric key never counts, and repeated
  signature bytes count only once.
- **`VerifyAll`** needs exactly one signature per key. A missing, extra or
  repeated signer fails it. **`VerifyThreshold`** lets extra signatures fail.
- **Each signature may have its own external data**
  (`ExternalAADForSignature`, by its index in wire order) instead of a shared
  `ExternalAAD`.
- **A budget comes first.** Signatures times keys may not exceed
  `MaxVerificationPairs` (default 4,096), checked before any external data is
  resolved or any signature is checked. `VerifySignatures` throws, the other
  two fail.
- `Sig_structure` is encoded once per signature, whatever the number of keys.

`COSESign.Sign`, `AddSignature`, `Verify` and `TryVerifyAny` also take a
`COSEKey`. They then sign only with a key allowed to sign and verify only with
a key allowed to verify.

## Where the key came from

Verifying with a public key answers *“was this signed with that key”*. It does
not answer *“why should I believe that key belongs to that meter”* — and in a
regulated setting the second question is the one that matters. A certificate
chain answers it, if it is checked properly:

```csharp
message.VerifyWithCertificateChain(trustAnchors, out var signer, out var errorResponse);
// signer is the end-entity certificate: CN=Meter 1ISA0000000042
```

**The two halves are never checked apart.** A chain that validates beautifully
says nothing about the message it arrived with unless the key of its
end-entity certificate is the key that verified the signature. Presenting
somebody else's genuine certificate while signing with your own key is the
obvious attack, and it fails here on the signature, not on the chain — there
is a test that does exactly that.

What is validated: every certificate signed by the next, the last one anchored
in a trust anchor the caller supplies, validity periods (at a chosen point in
time, so an old record can be checked as of when it was made), the CA flag and
`keyCertSign` on every issuer, `digitalSignature` on the end entity, and the
`x5t` thumbprint against the certificate that actually travelled.

The path also has to keep the constraints its certificates state, configured
anchors included, by the same rules as Vanaheimr COSE:

- **`pathLenConstraint`** on every issuer; a self-issued CA during a key
  rollover does not count.
- **Name constraints** (permitted and excluded subtrees of DNS names, mail
  addresses, URI hosts, IP ranges and directory names) on everything a CA
  issued below it.
- **Extended key usage**: a certificate that restricts it passes only when the
  caller names the purpose, `RequiredExtendedKeyUsage`. The end entity must
  name it explicitly, an issuer that restricts its usage must allow it.
- **Certificate policies**: a `RequiredCertificatePolicy` has to be asserted by
  the end entity and every intermediate. `anyPolicy` and
  `anyExtendedKeyUsage` are not accepted as a request.
- **Critical extensions** this implementation cannot process refuse the path,
  and so do policy mappings, policy constraints and `inhibitAnyPolicy`, which
  would need a policy tree.
- **Several anchors of one subject**, as a key rollover leaves them, are each
  tried until one completes a valid path.

Revocation is checked only through a local, synchronous callback,
`CheckRevocation`, asked for every certificate but the anchor; only an
explicit `COSERevocationStatus.Good` passes. And the answer stops at *“this
key belongs to that subject, attested by someone I trust”* — whether that
subject may state what it states is the caller's question.

```csharp
message.VerifyWithCertificateChain(trustAnchors, out var signer, out var errorResponse,
                                   RequiredExtendedKeyUsage:  "1.3.6.1.5.5.7.3.3",
                                   RequiredCertificatePolicy: "1.2.3.4",
                                   CheckRevocation:           (certificate, issuer, at) => COSERevocationStatus.Good);
```

A single certificate travels as a bare byte string, two or more as an array,
end-entity first; the trust anchor need not be included.

**A certificate is read only if it is DER**, as RFC 5280 requires: one
certificate, every length in its shortest form, nothing after it. Bouncy
Castle would also read BER, and what it hands back encodes the certificate
anew, so without that check an `x5t` would be compared with bytes the sender
never sent: the honest thumbprint over what travelled would fail, and one over
an encoding nobody saw would pass. Since the bytes that are accepted are the
bytes Bouncy Castle writes, the thumbprint covers what travelled.

### `crit` and honesty about what was checked

`COSEHeaderLabel.IsUnderstood` deliberately does *not* list `x5chain`, because
whether it is understood depends on what the caller is doing:
`Verify(publicKey, …)` has not looked at any certificate and must not claim
otherwise, so a message whose sender marked `x5chain` critical is **refused**
there and **accepted** by `VerifyWithCertificateChain`. Same message, different
answer, and the difference is truthful.

### What a key allows, and what a message may claim

A `COSEKey` keeps to its own restrictions (RFC 9052 §7.1), as Vanaheimr COSE
0.17.0 does:

- **`key_ops`** is enforced on every `COSEKey` route: `COSESign1.Sign`/`Verify`, `COSESign.Sign`/`AddSignature`/`Verify`,
  `COSEMac0`, `COSEMac`, `COSEEncrypt0`, `COSEEncrypt` and every recipient.
  Signing needs `sign` and verifying needs `verify`. MAC creation needs
  `MAC create` and MAC verification needs `MAC verify`. Encryption needs
  `encrypt` or `wrap key` and decryption needs `decrypt` or `unwrap key`.
  A key-encryption key needs `wrap key` or `encrypt` to wrap and `unwrap key`
  or `decrypt` to unwrap. An ECDH private key needs `derive key` or
  `derive bits`, and the peer's public key must have empty or absent `key_ops`.
  A key without `key_ops` is unrestricted. Text or unregistered labels grant
  nothing (`COSEKey.AllowsOperation`, `RequireOperation`).
- **Empty `key_ops`** are only meaningful on the public half of a key agreement
  key. Anywhere else they are refused. `ToPublicCOSEKey()` produces them for a
  key that may only derive.
- **The key's own `alg`** and its type must fit the algorithm in use
  (`RequireAlgorithm`). RSA algorithms need an RSA key. ML-DSA and composite
  need an AKP key. ECDSA needs EC2 and EdDSA needs Ed25519 or Ed448.
  A fully specified algorithm needs its curve. ECDH needs an agreement curve.
  Everything else needs a symmetric key.
- **A key map with a label given twice**, or with a label that is neither an
  integer nor text, is refused.
- **An `alg` header that contradicts the algorithm in use** is refused in
  either bucket, even when the caller passes `ExpectedAlgorithm`. So is an
  `alg` that is text or unregistered (`COSEHeaders.PermitsAlgorithm`). This
  holds for verification, for MAC and decryption, and when creating a message
  with headers of your own. A recipient with such a header is skipped.

A recipient whose key is not allowed is *skipped* rather than fatal, so a
restricted key can still find the recipient it is meant for. The same holds on
`COSESign` and its signer policies. The overloads that take Bouncy Castle keys
carry no `key_ops` and are not restricted.

## Countersignatures: signing someone else's signature

A countersignature (RFC 9338) is not another signature of the payload — it is
a signature **of a signature**. It lives in the *unprotected* bucket, so it can
be added to a finished message without changing a byte of what was signed:

```csharp
var released = signedByStation.AddCountersignature(operatorKey, COSEAlgorithm.ES384, operatorKeyId);

released.Verify(stationPublicKey, out var bodyError);                    // still valid, same bytes
released.VerifyCountersignature(released.Countersignatures[0],
                                operatorPublicKey, out var counterError);
```

**Which of the two to reach for** is decided by one question: does the party
have something of its own to say?

| Situation | Mechanism |
|-----------|-----------|
| A charging station bundles signed meter readings and adds its own metadata | it signs a **new payload** — nest a `COSE_Sign1` whose payload contains the readings |
| An operator vouches for the station's signature before the data goes to the customer | it says nothing new — **countersign**, so the station's signature stays independently verifiable |
| Several parties each assert the same payload | one `COSE_Sign` with several signatures |

The version 2 structure of RFC 9338 is the one implemented here, and the
difference is not cosmetic: the countersignature of RFC 8152 covered the
payload but **not** the signature it was countersigning, so it never actually
attested to having seen it. Version 2 appends that signature as
`other_fields`, which is why replacing the body signature — even with another
valid one over the same payload — invalidates the countersignature. There is a
test that does exactly that.

The countersignature of RFC 8152 is still **read**, at header parameter 7,
because RFC 9052 §3.1 says it "must be understood by new implementations, to
remain compatible with senders that adhere to" RFC 8152:

```csharp
foreach (var legacy in message.RFC8152Countersignatures)
    message.VerifyRFC8152Countersignature(legacy, publicKey, out var error);
```

A valid one says that its signer signed this payload under this protected
bucket, and nothing about the body signature: replace that, and the RFC 8152
countersignature still verifies. That is a test too, against the COSE working
group's own examples `countersign/signed1-01` and `signed1-02`. Nothing here
writes one. `AddCountersignature` writes version 2.

## Resource limits

Every message and key parser — `COSESign1`, `COSESign`, `COSEMac0`,
`COSEMac`, `COSEEncrypt0`, `COSEEncrypt`, `COSEKey` and a standalone
`COSERecipient` — takes an optional `COSEParseLimits` as its last argument.
Without it, `COSEParseLimits.Default` applies. These are the defaults of
Vanaheimr COSE 0.17.0 (`DEFAULT_COSE_LIMITS`), and an application can tighten
them per call:

| Property | Default | Scope |
| --- | ---: | --- |
| `MaxMessageBytes` | 32 MiB | Whole input before decoding, or the encoded size of a supplied `CBORValue` |
| `MaxDepth` | 64 | CBOR nesting depth, with the root at zero. The hard ceiling is 64 |
| `MaxItems` | 65,536 | Data items of the outer CBOR tree: every tag, map key and value, array element and the root |
| `MaxSignatures` | 64 | Signatures of a COSE_Sign, or the COSE_Sign1 signature plus its countersignatures under labels 7 and 11 |
| `MaxRecipients` | 128 | Total across all branches of a COSE_Encrypt, COSE_Mac or standalone recipient |
| `MaxRecipientDepth` | 8 | Recipient levels, with the outermost as level one |

The size is checked before a byte is decoded. Items and depth are checked
while decoding (`CBORReaderOptions.MaxItems`). The signature and recipient
counts are checked before a single signature or recipient is parsed. A supplied
`CBORValue` is walked first, so a deeply nested value is refused before it is
copied or re-encoded. An exceeded limit makes `TryParse` fail and `Parse`
throw a `COSEException`. A negative limit, or a depth above 64, cannot be
constructed. A protected header byte string is decoded on its own, within its
own length and the default depth. Payloads are opaque. Limits apply again
when an embedded message is opened. Bound detached content and the number of
application layers at the transport boundary.

### One exception type

A failed verification is a `false` with a reason. Malformed COSE input makes
`TryParse` fail and makes `Parse` throw a `COSEException`. This now holds for
`COSEMac0`, `COSEMac`, `COSEEncrypt0` and `COSEEncrypt` too, which now also have
`Parse`. When the CBOR codec is the reason, the original `CBORException` is the
`InnerException`. That is true for the message itself, a protected header
bucket (`COSEHeaders.ParseProtected`), a nested signature or recipient, and
for encoding a COSE structure the codec cannot write. A `COSEException`
without an inner exception means the CBOR was readable but is not the COSE
structure it claims to be. Only `CBORValue.Parse` and `ToByteArray` called
directly still throw the codec's own exceptions. Vanaheimr COSE 0.17.0 does
the same with its `CoseError` and the `CborError` as its `cause`.

### Who owns the bytes

Messages, recipients, signatures, header buckets, keys and certificate
hashes copy every byte array they are given, including the byte strings
nested in CBOR header values and key parameters. Every byte array they
return, and every CBOR tree from `ToCBOR`, is a fresh copy too. Changing
the input after construction, or changing a returned `Payload`, `Signature`,
`Tag`, `Ciphertext`, `ProtectedHeaderBytes` or `D`, leaves the object and
what it verifies unchanged. The same holds for a message parsed from a
`CBORValue` the caller later changes. `Signatures`, `Recipients`,
`Parameters`, `AdditionalParameters` and the other lists are read-only, and
a cast to an array does not get past that. To change a message, build a new
one, or change a copy of `ToByteArray()` and parse it again. Each read of a
byte property allocates a copy, so read it once into a local when you need it
several times. Vanaheimr COSE 0.17.0 freezes its objects in the same way.

## Five things that are easy to get wrong

1. **The signature never covers the message.** It covers the `Sig_structure`
   `["Signature1", protected, external_aad, payload]` (RFC 9052 §4.4).
   The CBOR tag is therefore *not* signed: the same message with and without
   tag 18 carries the very same signature bytes.
2. **The protected bucket is kept verbatim.** A re-serialization that differs
   in a single byte — a non-preferred integer head, a different map order —
   invalidates every signature made over the original bytes. `COSESign1` never
   re-encodes it.
3. **An empty protected bucket is `h''`, not `h'A0'`.** A zero-length byte
   string, not an encoded empty map. `COSEHeaders.ToProtectedByteArray()`
   returns the empty array for it, and the parser never "repairs" it.
4. **ECDSA signatures are `r ‖ s`, not DER.** Each component is zero-padded to
   the width of the group order (RFC 9053 §2.1) — 64 bytes on P-256, 132 on
   P-521. Bouncy Castle and the .NET signers produce DER by default; handing a
   DER signature to `Verify` produces an error message that says so.
5. **Only what is protected can be trusted.** The key identifier of nearly
   every deployed message lives in the *unprotected* bucket. `Verify` refuses
   to silently trust an algorithm stated there: pass `ExpectedAlgorithm` to
   accept it deliberately.

Key material has its own version of the same trap: coordinates and private
keys are fixed-width byte strings whose **leading zeroes must be preserved**
(RFC 9053 §7.1.1). A plain big-integer serialization shortens them, and the
resulting keys are rejected elsewhere. `COSEKey` always pads, and verifies the
width when reading.

## Golden vectors

The tests in [`StyxTests/Illias/COSE/`](../../../StyxTests/Illias/COSE) are
pinned against the ECDSA examples of RFC 9052 — Appendix C.2.1 for
`COSE_Sign1`, C.1.1 and C.1.2 for `COSE_Sign`, the latter with one signature
on P-256 and one on P-521 — and the `sign1-tests` of the
[COSE working group example repository](https://github.com/cose-wg/Examples),
taken from their machine-readable form rather than retyped. The
countersignature vector is the worked example of RFC 9338 Appendix A.2.1,
which the RFC prints in diagnostic notation only: the message is assembled
from the documented parts, and that both its body signature and its
countersignature then verify against the published keys is what proves the
assembly and the transcription.

**HMAC** is pinned against [RFC 4231](https://www.rfc-editor.org/rfc/rfc4231),
the canonical HMAC-SHA-2 vectors — including the four-byte key of Test Case 2,
which the implementation must *not* refuse, and the 131-byte key of Test Case 7,
which it has to hash down before use. RFC 9052's only `COSE_Mac0` example uses
AES-CBC-MAC rather than HMAC, so no published message pins the structure and the
primitive at once; the structure is pinned against that example all the same —
its 37 bytes are parsed, checked field by field, re-encoded identically and its
`MAC_structure` asserted — and the primitive against RFC 4231.

**The encrypted and enveloped structures** are pinned against RFC 9052
Appendix C.5.4 and the COSE working group examples. C.5.4 is a `COSE_Mac` whose
recipient wraps the content key under a published 256-bit key: unwrapping it
and recomputing the tag reproduces the RFC's published value byte for byte,
which pins the key wrap, the recipient structure, the `"MAC"` context and HMAC
in one chain. The working group's AES-GCM examples carry whole messages
*together with their intermediates* — the `Enc_structure` as hex, the content
key, the nonce — and every one of those is checked rather than only the final
bytes: a message that comes out right by way of a wrong additional-data
structure stops coming out right the moment anything changes.

**ECDH-ES** is pinned against all 31 ephemeral-static ECDH examples of the
working group — P-256, P-521 and X25519, direct and wrapped, under AES-GCM and
HMAC — at every step they publish: the agreed secret from both sides, the
encoded `COSE_KDF_Context`, the derived key, then the whole message, written
byte for byte and opened from its published bytes. The table is transcribed
from COSE.TS's corpus, so both implementations meet the same values, and the
two agree byte for byte beyond them too — with salt and party information, on
X448, brainpool and P-384. RFC 7748's X25519 key pairs are checked as well.

**EdDSA** is pinned against RFC 8032 — Section 7.1 for Ed25519, Section 7.4 for
Ed448 — and those are checked harder than any ECDSA vector allows: EdDSA has no
nonce to draw, so its published signatures are not merely verifiable but
*recomputable*, and the tests reproduce them byte for byte.

ECDSA is randomized, so published signature bytes generally cannot be
reproduced by signing — but they can be *verified*, which is the stronger
statement: a single wrong byte anywhere in the `Sig_structure`, the header
buckets or the key would make the verification fail. Where the signer used
RFC 6979, reproduction is available too, and the tests take it.

**ML-DSA** has no small published vector to paste in, so it is pinned by the
properties RFC 9964 fixes — the key and signature sizes, the seed-derived key
pair, the label-shifting AKP parameters — and then, decisively, by the
[conformance suite](https://github.com/Vanaheimr/MCBORConformanceTests), which
signs every case with this implementation *and* with the TypeScript one and
compares the bytes. That is also where the open question of RFC 9964 was
settled by measurement: Bouncy Castle's deterministic ML-DSA and
`@noble/post-quantum`'s `extraEntropy: false` produce identical signatures.

## A note on German calibration law

COSE does not make a data format legally usable in the regulated part of the
charging infrastructure. That follows from the type approval of the measuring
instrument and from the data being checkable with the verification software the
conformity assessment covers — in practice OCMF or a signed meter format today,
not a free-form CBOR structure.

What this implementation is for is the integrity of measurement data along the
rest of the chain, and for the conversation about what a digital, signed SI
quantity should look like.

## References

- [RFC 9052](https://www.rfc-editor.org/rfc/rfc9052) — COSE: Structures and Process
- [RFC 9053](https://www.rfc-editor.org/rfc/rfc9053) — COSE: Initial Algorithms
- [RFC 2104](https://www.rfc-editor.org/rfc/rfc2104) — HMAC: Keyed-Hashing for Message Authentication
- [RFC 4231](https://www.rfc-editor.org/rfc/rfc4231) — HMAC-SHA-2 test vectors
- [RFC 3394](https://www.rfc-editor.org/rfc/rfc3394) — AES Key Wrap Algorithm
- [RFC 9864](https://www.rfc-editor.org/rfc/rfc9864) — Fully-Specified Algorithms for JOSE and COSE
- [RFC 6979](https://www.rfc-editor.org/rfc/rfc6979) — Deterministic ECDSA
- [RFC 8032](https://www.rfc-editor.org/rfc/rfc8032) — EdDSA: Ed25519 and Ed448
- [RFC 9964](https://www.rfc-editor.org/rfc/rfc9964) — ML-DSA for JOSE and COSE
- [FIPS 204](https://doi.org/10.6028/NIST.FIPS.204) — Module-Lattice-Based Digital Signature Standard
- [RFC 9338](https://www.rfc-editor.org/rfc/rfc9338) — COSE: Countersignatures
- [RFC 9360](https://www.rfc-editor.org/rfc/rfc9360) — COSE: Header Parameters for X.509 Certificates
- [RFC 9679](https://www.rfc-editor.org/rfc/rfc9679) — COSE Key Thumbprint
- [IANA COSE registries](https://www.iana.org/assignments/cose/cose.xhtml)
