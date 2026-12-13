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

using System.Text;

using Org.BouncyCastle.X509;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Crypto.Parameters;

using org.GraphDefined.Vanaheimr.Illias;

#endregion

namespace org.GraphDefined.Vanaheimr.Illias.Tests
{

    /// <summary>
    /// The constraints a certificate path places on itself: path length, name
    /// constraints, extended key usage, certificate policies, critical
    /// extensions and a local revocation check.
    ///
    /// The certificates are the ones of Vanaheimr COSE's chain-policy tests,
    /// built from the same DER and signed with the same deterministic Ed25519
    /// keys, so both libraries answer the same questions about the same bytes.
    /// </summary>
    [TestFixture]
    public class COSECertificatePathTests
    {

        #region Data

        private const           String          CodeSigning  = "1.3.6.1.5.5.7.3.3";
        private const           String          Policy1234   = "1.2.3.4";

        private static readonly Byte[]          payload      = "This is the content.".ToUTF8Bytes();
        private static readonly DateTimeOffset  at           = new (2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        private sealed record Party(String CN, Byte Id, Ed25519PrivateKeyParameters Key, Byte[] SubjectPublicKeyInfo);

        private static readonly Party root    = NewParty("Root",          1);
        private static readonly Party issuer  = NewParty("Manufacturer",  2);
        private static readonly Party meter   = NewParty("Meter",         3);

        private static readonly Byte[] usage   = Ext(37, Seq(Hex("06082B06010505070303")));   // codeSigning
        private static readonly Byte[] policy  = Ext(32, Seq(Seq(Hex("06032A0304"))));        // 1.2.3.4

        private static readonly X509Certificate anchor        = Issue(root,   root,   CA(1));
        private static readonly X509Certificate intermediate  = Issue(issuer, root,   CA(0), policy);
        private static readonly X509Certificate leaf          = Issue(meter,  issuer, usage, policy);
        private static readonly COSECertificateChain chain    = new ([leaf, intermediate]);

        #endregion

        #region DER and certificate helpers

        private static Byte[] Hex(String Text)
            => Convert.FromHexString(Text);

        private static Byte[] Der(Int32 Tag, params Byte[][] Parts)
        {

            var body    = Parts.SelectMany(static part => part).ToArray();
            var n       = body.Length;
            Byte[] length = n < 128 ? [(Byte) n]
                          : n < 256 ? [0x81, (Byte) n]
                          :           [0x82, (Byte) (n >> 8), (Byte) (n & 255)];

            return [(Byte) Tag, .. length, .. body];

        }

        private static Byte[] Seq (params Byte[][] Parts)          => Der(0x30, Parts);
        private static Byte[] Text(Int32 Tag, String Value)        => Der(Tag, Encoding.ASCII.GetBytes(Value));
        private static Byte[] Name(String CN)                      => Seq(Der(0x31, Seq(Hex("0603550403"), Text(12, CN))));
        private static Byte[] Ext (Byte Oid, Byte[] Value)         => Seq(Hex("0603551D"), [Oid], Hex("0101FF"), Der(4, Value));
        private static Byte[] CA  (Byte Limit)                     => Ext(19, Seq(Hex("0101FF0201"), [Limit]));

        private static Party NewParty(String CN, Byte Id)
        {
            var key = new Ed25519PrivateKeyParameters(Enumerable.Repeat(Id, 32).ToArray(), 0);
            return new Party(CN, Id, key, [.. Hex("302A300506032B6570032100"), .. key.GeneratePublicKey().GetEncoded()]);
        }

        private static Byte[] IssueBytes(Party Subject, Party Parent, params Byte[][] Extensions)
        {

            var algorithm  = Hex("300506032B6570");
            var tbs        = Seq(Hex("A003020102"), Der(2, [Subject.Id]), algorithm, Name(Parent.CN),
                                 Seq(Text(23, "250101000000Z"), Text(23, "350101000000Z")), Name(Subject.CN),
                                 Subject.SubjectPublicKeyInfo,
                                 Der(0xA3, Seq(Extensions)));

            var signer     = new Ed25519Signer();
            signer.Init(true, Parent.Key);
            signer.BlockUpdate(tbs, 0, tbs.Length);

            return Seq(tbs, algorithm, Der(3, [0, .. signer.GenerateSignature()]));

        }

        private static X509Certificate Issue(Party Subject, Party Parent, params Byte[][] Extensions)
            => new X509CertificateParser().ReadCertificate(IssueBytes(Subject, Parent, Extensions));

        /// <summary>
        /// Whether a COSE_X509 holding just this certificate is accepted:
        /// the place where Vanaheimr COSE's parser would refuse it.
        /// </summary>
        private static Boolean Readable(Party Subject, Party Parent, params Byte[][] Extensions)
            => COSECertificateChain.TryParse(CBORValue.FromBytes(IssueBytes(Subject, Parent, Extensions)), out _, out _);

        private static Boolean Valid(COSECertificateChain  Chain,
                                     X509Certificate[]     Anchors,
                                     String?               Purpose   = CodeSigning,
                                     String?               Policy    = Policy1234)

            => Chain.Validate(Anchors, out _, at, Purpose, Policy);

        #endregion


        #region PathLenConstraint_applies_to_included_and_external_trust_anchors()

        [Test]
        public void PathLenConstraint_applies_to_included_and_external_trust_anchors()
        {

            var limited = Issue(root, root, CA(0));

            Assert.That(chain.Validate([anchor], out var errorResponse, at, CodeSigning, Policy1234),  Is.True, errorResponse);
            Assert.That(Valid(chain, [limited]),                                                       Is.False);
            Assert.That(Valid(new COSECertificateChain([leaf, intermediate, limited]), [limited]),     Is.False);
            Assert.That(Readable(root, root, CA(255)),                                                 Is.False);

        }

        #endregion

        #region A_self_issued_CA_during_rollover_does_not_count_against_the_path_length()

        [Test]
        public void A_self_issued_CA_during_rollover_does_not_count_against_the_path_length()
        {

            var replacement  = NewParty(root.CN, 7);
            var rollover     = Issue(replacement, root,        CA(0));
            var renewed      = Issue(meter,       replacement, usage);

            Assert.That(new COSECertificateChain([renewed, rollover]).Validate([Issue(root, root, CA(0))], out var errorResponse, at, CodeSigning),
                        Is.True, errorResponse);

        }

        #endregion

        #region Every_anchor_of_the_matching_subject_is_tried()

        [Test]
        public void Every_anchor_of_the_matching_subject_is_tried()
        {

            var other  = NewParty(root.CN, 4);
            var wrong  = Issue(other, other, CA(1));

            Assert.That(Valid(chain, [wrong]),          Is.False);
            Assert.That(Valid(chain, [wrong, anchor]),  Is.True);
            Assert.That(Valid(chain, [anchor, wrong]),  Is.True);

        }

        #endregion

        #region An_explicit_purpose_and_a_continuous_policy_are_required()

        [Test]
        public void An_explicit_purpose_and_a_continuous_policy_are_required()
        {

            Assert.That(Valid(chain, [anchor], Purpose: null,                Policy: null),       Is.False);
            Assert.That(Valid(chain, [anchor], Purpose: "1.3.6.1.5.5.7.3.1"),                     Is.False);
            Assert.That(Valid(chain, [anchor], Policy:  "1.2.3.5"),                               Is.False);

            var missing = new COSECertificateChain([leaf, Issue(issuer, root, CA(0))]);
            Assert.That(Valid(missing, [anchor]),                                                 Is.False);

            var unknown = Issue(meter, issuer, usage, policy, Ext(100, Seq()));
            Assert.That(Valid(new COSECertificateChain([unknown, intermediate]), [anchor]),       Is.False);

        }

        #endregion

        #region An_exact_policy_and_purpose_are_required_and_issuer_restrictions_apply()

        [Test]
        public void An_exact_policy_and_purpose_are_required_and_issuer_restrictions_apply()
        {

            var anyPolicy   = Ext(32, Seq(Seq(Hex("0604551D2000"))));
            var serverAuth  = Ext(37, Seq(Hex("06082B06010505070301")));
            var restricted  = Issue(issuer, root,   CA(0), policy, serverAuth);
            var wildcard    = Issue(meter,  issuer, usage, anyPolicy);

            Assert.That(Valid(new COSECertificateChain([leaf,     restricted]),   [anchor]),  Is.False);
            Assert.That(Valid(new COSECertificateChain([wildcard, intermediate]), [anchor]),  Is.False);
            Assert.That(Valid(chain, [anchor], Policy:  "2.5.29.32.0"),                       Is.False);
            Assert.That(Valid(chain, [anchor], Purpose: "2.5.29.37.0"),                       Is.False);

        }

        #endregion

        #region Policy_mappings_and_duplicate_policy_identifiers_are_refused()

        [Test]
        public void Policy_mappings_and_duplicate_policy_identifiers_are_refused()
        {

            var oid       = Hex("06032A0304");
            var mappings  = Ext(33, Seq(Seq(oid, Hex("06032A0305"))));
            var mapped    = Issue(issuer, root, CA(0), policy, mappings);

            Assert.That(Valid(new COSECertificateChain([leaf, mapped]), [anchor]),  Is.False);
            Assert.That(Readable(meter, issuer, Ext(32, Seq(Seq(oid), Seq(oid)))),  Is.False);

        }

        #endregion

        #region Revocation_is_asked_for_each_issued_certificate_and_Sign1_passes_the_options_through()

        [Test]
        public void Revocation_is_asked_for_each_issued_certificate_and_Sign1_passes_the_options_through()
        {

            var message  = COSESign1.Sign(payload,
                                          new Ed25519PrivateKeyParameters(Enumerable.Repeat(meter.Id, 32).ToArray(), 0),
                                          new COSEHeaders([
                                              (COSEHeaderLabel.Algorithm, COSEAlgorithm.Ed25519.ToCBOR()),
                                              (COSEHeaderLabel.X5Chain,   chain.ToCBOR())
                                          ]));

            var visited  = new List<Int32>();

            var verified = message.VerifyWithCertificateChain([anchor], out _, out var errorResponse,
                                                              At:                         at,
                                                              RequiredExtendedKeyUsage:   CodeSigning,
                                                              RequiredCertificatePolicy:  Policy1234,
                                                              CheckRevocation:            (certificate, parent, time) => {
                                                                  visited.Add(certificate.SerialNumber.IntValue);
                                                                  Assert.That(time,                                     Is.EqualTo(at));
                                                                  Assert.That(certificate.IssuerDN.Equivalent(parent.SubjectDN),  Is.True);
                                                                  return COSERevocationStatus.Good;
                                                              });

            Assert.That(verified,  Is.True, errorResponse);
            Assert.That(visited,   Is.EqualTo(new[] { 3, 2 }));

            foreach (var status in new[] { COSERevocationStatus.Unknown, COSERevocationStatus.Revoked })
                Assert.That(message.VerifyWithCertificateChain([anchor], out _, out _,
                                                               At:                         at,
                                                               RequiredExtendedKeyUsage:   CodeSigning,
                                                               RequiredCertificatePolicy:  Policy1234,
                                                               CheckRevocation:            (certificate, _, _) => certificate.SerialNumber.IntValue == 2 ? status : COSERevocationStatus.Good),
                            Is.False);

            Assert.That(chain.Validate([anchor], out _, at, CodeSigning, Policy1234, (_, _, _) => throw new InvalidOperationException("offline")),
                        Is.False);

        }

        #endregion


        #region Name subtrees

        private static Byte[] Dns      (String Value) => Text(0x82, Value);
        private static Byte[] Email    (String Value) => Text(0x81, Value);
        private static Byte[] Uri      (String Value) => Text(0x86, Value);
        private static Byte[] Directory(String Value) => Der (0xA4, Name(Value));
        private static Byte[] IP       (String Value) => Der (0x87, Hex(Value));

        private static Boolean Permitted(Byte[] Base, params Byte[][] Names)
        {

            var constraint  = Ext(30, Seq(Der(0xA0, Seq(Base))));
            var caCert      = Issue(issuer, root,   CA(0), constraint);
            var signed      = Issue(meter,  issuer, Ext(17, Seq(Names)));

            return new COSECertificateChain([signed, caCert]).Validate([anchor], out _, at);

        }

        private static Boolean ConstraintReadable(Byte[] Base)
            => Readable(issuer, root, CA(0), Ext(30, Seq(Der(0xA0, Seq(Base)))));

        #endregion

        #region DNS_names_are_checked_at_label_boundaries_and_against_excluded_subtrees_of_an_anchor()

        [Test]
        public void DNS_names_are_checked_at_label_boundaries_and_against_excluded_subtrees_of_an_anchor()
        {

            Assert.That(Permitted(Dns("example.org"), Dns("A.Example.org")),                        Is.True);
            Assert.That(Permitted(Dns("example.org"), Dns("a.example.org"), Dns("badexample.org")),  Is.False);

            var constraint  = Ext(30, Seq(Der(0xA1, Seq(Dns("blocked.example.org")))));
            var blocked     = Issue(meter, issuer, Ext(17, Seq(Dns("x.blocked.example.org"))));
            var path        = new COSECertificateChain([blocked, intermediate]);

            Assert.That(path.Validate([anchor],                          out var errorResponse, at),  Is.True, errorResponse);
            Assert.That(path.Validate([Issue(root, root, CA(1), constraint)], out _,            at),  Is.False);

        }

        #endregion

        #region Subject_DN_mailboxes_URI_hosts_and_masked_IP_addresses_are_matched()

        [Test]
        public void Subject_DN_mailboxes_URI_hosts_and_masked_IP_addresses_are_matched()
        {

            Assert.That(Permitted(Directory("Meter"),        Dns("example.org")),                     Is.True);
            Assert.That(Permitted(Directory("Other"),        Dns("example.org")),                     Is.False);
            Assert.That(Permitted(Email(".example.org"),     Email("a@sub.example.org")),             Is.True);
            Assert.That(Permitted(Email("example.org"),      Email("a@sub.example.org")),             Is.False);
            Assert.That(Permitted(Uri("example.org"),        Uri("https://example.org/a")),           Is.True);
            Assert.That(Permitted(Uri("example.org"),        Uri("https://example.org@other.org/a")), Is.False);
            Assert.That(Permitted(Uri("example.org"),        Uri("urn:example:123")),                 Is.False);
            Assert.That(Permitted(IP("C0000200FFFFFF00"),    IP("C0000201")),                         Is.True);
            Assert.That(Permitted(IP("C0000200FFFFFF00"),    IP("C0000301")),                         Is.False);
            Assert.That(Permitted(IP("20010DB8000000000000000000000000FFFFFFFF000000000000000000000000"),
                                  IP("20010DB8000000000000000000000001")),                            Is.True);

        }

        #endregion

        #region Malformed_and_unsupported_constraints_are_refused()

        [Test]
        public void Malformed_and_unsupported_constraints_are_refused()
        {

            Assert.That(ConstraintReadable(IP("FF")),                                       Is.False);
            Assert.That(ConstraintReadable(Der(0x88, Hex("2A03"))),                         Is.False);
            Assert.That(ConstraintReadable(Dns("example.org")),                             Is.True);
            Assert.That(Readable(issuer, root, CA(0), Ext(30, Seq())),                      Is.False);
            Assert.That(Permitted(IP("FF"), Dns("example.org")),                            Is.False);

            Assert.That(Permitted(Uri("example.org"),     Uri("invalid")),                  Is.False);
            Assert.That(Permitted(Email("a@example.org"), Email("a@example.org")),          Is.True);
            Assert.That(Permitted(Email("a@example.org"), Email("b@example.org")),          Is.False);
            Assert.That(Permitted(Email("example.org"),   Email("invalid")),                Is.False);

            var constraint  = Ext(30, Seq(Der(0xA0, Seq(Dns("example.org")))));
            var invalid     = Issue(meter, issuer, constraint);

            Assert.That(Valid(new COSECertificateChain([invalid, intermediate]), [anchor], Purpose: null, Policy: null),  Is.False);

        }

        #endregion

    }

}
