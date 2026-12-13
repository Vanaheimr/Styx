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
using System.Text.RegularExpressions;
using System.Diagnostics.CodeAnalysis;

using Org.BouncyCastle.X509;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.X509;

#endregion

namespace org.GraphDefined.Vanaheimr.Illias
{

    /// <summary>
    /// What a local revocation source says about a certificate.
    /// Only Good lets a certificate path pass.
    /// </summary>
    public enum COSERevocationStatus
    {
        Good,
        Revoked,
        Unknown
    }


    /// <summary>
    /// A local, synchronous revocation check of one certificate of a path,
    /// given the certificate that issued it and the instant of validation.
    /// </summary>
    public delegate COSERevocationStatus COSERevocationCheck(X509Certificate  Certificate,
                                                             X509Certificate  Issuer,
                                                             DateTimeOffset   At);


    /// <summary>
    /// An X.501 name as a path validation compares it: a sequence of relative
    /// distinguished names, each a sorted set of "oid=value" with the value
    /// trimmed, its white space collapsed and lower-cased. Two names are
    /// equivalent when they have the same RDNs in the same order, and a name
    /// is within a directoryName subtree when the subtree's RDNs are its first
    /// RDNs. Vanaheimr COSE compares names the same way.
    /// </summary>
    internal sealed class COSEDistinguishedName
    {

        private static readonly Regex whiteSpace = new(@"\s+", RegexOptions.Compiled);

        public IReadOnlyList<IReadOnlyList<String>>   RDNs          { get; }

        public IReadOnlyList<(String Oid, String Value)> Attributes  { get; }

        private COSEDistinguishedName(IReadOnlyList<IReadOnlyList<String>>      RDNs,
                                      IReadOnlyList<(String Oid, String Value)>  Attributes)
        {
            this.RDNs        = RDNs;
            this.Attributes  = Attributes;
        }


        public static Boolean TryParse(Asn1Encodable                                     Name,
                                       [NotNullWhen(true)]  out COSEDistinguishedName?   DistinguishedName,
                                       [NotNullWhen(false)] out String?                  ErrorResponse)
        {

            DistinguishedName = null;

            try
            {

                var rdns        = new List<IReadOnlyList<String>>();
                var attributes  = new List<(String, String)>();

                foreach (var relative in Asn1Sequence.GetInstance(Name.ToAsn1Object()))
                {

                    var rdn = new List<String>();

                    foreach (var member in Asn1Set.GetInstance(relative))
                    {

                        var pair = Asn1Sequence.GetInstance(member);

                        if (pair.Count != 2)
                        {
                            ErrorResponse = "An attribute of an X.509 name must be a type and a value!";
                            return false;
                        }

                        var oid = DerObjectIdentifier.GetInstance(pair[0]).Id;

                        if (!TryReadString(pair[1].ToAsn1Object(), out var text))
                        {
                            ErrorResponse = $"The value of the attribute {oid} of an X.509 name is not a string type an X.509 name may use!";
                            return false;
                        }

                        attributes.Add((oid, text));
                        rdn.Add(oid + "=" + Normalize(text));

                    }

                    if (rdn.Count == 0)
                    {
                        ErrorResponse = "A relative distinguished name cannot be empty!";
                        return false;
                    }

                    rdn.Sort(String.CompareOrdinal);
                    rdns.Add(rdn);

                }

                DistinguishedName  = new COSEDistinguishedName(rdns, attributes);
                ErrorResponse      = null;
                return true;

            }
            catch (Exception e) when (e is ArgumentException or InvalidCastException or IOException)
            {
                ErrorResponse = $"An X.509 name could not be read: {e.Message}";
                return false;
            }

        }


        /// <summary>
        /// The string types an X.509 name may use, as Vanaheimr COSE reads them:
        /// UTF8String, PrintableString, TeletexString (as Latin-1), IA5String,
        /// BMPString (UTF-16BE) and UniversalString (UTF-32BE).
        /// </summary>
        private static Boolean TryReadString(Asn1Object Value, [NotNullWhen(true)] out String? Text)
        {

            Text = Value switch {
                       DerUtf8String       utf8       => utf8.     GetString(),
                       DerPrintableString  printable  => printable.GetString(),
                       DerT61String        teletex    => Encoding.Latin1.GetString(teletex.GetOctets()),
                       DerIA5String        ia5        => ia5.      GetString(),
                       DerBmpString        bmp        => bmp.      GetString(),
                       DerUniversalString  universal  => new UTF32Encoding(bigEndian: true, byteOrderMark: false).GetString(universal.GetOctets()),
                       _                              => null
                   };

            return Text is not null;

        }


        private static String Normalize(String Value)

            => whiteSpace.Replace(Value.Trim(), " ").ToLowerInvariant();


        public Boolean IsEmpty

            => RDNs.Count == 0;


        public Boolean IsEquivalentTo(COSEDistinguishedName Other)

            => RDNs.Count == Other.RDNs.Count && IsWithin(Other);


        /// <summary>
        /// Whether this name lies within the directoryName subtree Base,
        /// compared at complete RDN boundaries.
        /// </summary>
        public Boolean IsWithin(COSEDistinguishedName Base)
        {

            if (Base.RDNs.Count > RDNs.Count)
                return false;

            for (var i = 0; i < Base.RDNs.Count; i++)
            {
                if (!RDNs[i].SequenceEqual(Base.RDNs[i], StringComparer.Ordinal))
                    return false;
            }

            return true;

        }

        public override String ToString()

            => String.Join(", ", RDNs.Select(static rdn => String.Join("+", rdn)));

    }


    internal enum COSEGeneralNameKind
    {
        DNS,
        Email,
        URI,
        IP,
        Directory
    }


    /// <summary>
    /// The GeneralName forms a path validation matches against subtrees.
    /// </summary>
    internal sealed record COSEGeneralName(COSEGeneralNameKind     Kind,
                                           String?                 Text,
                                           Byte[]?                 Bytes,
                                           COSEDistinguishedName?  Directory);


    /// <summary>
    /// The extensions of one certificate that a path validation reads.
    /// </summary>
    internal sealed class COSEPathExtensions
    {

        public required COSEDistinguishedName                 Subject                  { get; init; }
        public required COSEDistinguishedName                 Issuer                   { get; init; }
        public          Boolean                               IsCertificateAuthority   { get; set; }
        public          Int64?                                PathLength               { get; set; }
        public          IReadOnlyList<String>?                ExtendedKeyUsage         { get; set; }
        public          IReadOnlyList<String>?                CertificatePolicies      { get; set; }
        public          IReadOnlyList<COSEGeneralName>        SubjectAltNames          { get; set; } = [];
        public          Boolean                               HasSubjectAltName        { get; set; }
        public          IReadOnlyList<COSEGeneralName>?       PermittedSubtrees        { get; set; }
        public          IReadOnlyList<COSEGeneralName>?       ExcludedSubtrees         { get; set; }
        public          List<String>                          UnsupportedExtensions    { get; }      = [];

        public Boolean HasNameConstraints

            => PermittedSubtrees is not null;

        public Boolean IsSelfIssued

            => Issuer.IsEquivalentTo(Subject);

    }


    /// <summary>
    /// The constraints a certificate path places on itself, as Vanaheimr COSE
    /// applies them: path length, name constraints, extended key usage,
    /// certificate policies, critical extensions it cannot process, and an
    /// optional local revocation check. Both libraries apply the same rules,
    /// so that they agree about what a valid path is.
    /// </summary>
    internal static class COSECertificatePath
    {

        public const String AnyExtendedKeyUsage  = "2.5.29.37.0";
        public const String AnyPolicy            = "2.5.29.32.0";
        public const String EmailAddress         = "1.2.840.113549.1.9.1";

        private const String BasicConstraintsOid      = "2.5.29.19";
        private const String KeyUsageOid              = "2.5.29.15";
        private const String ExtendedKeyUsageOid      = "2.5.29.37";
        private const String CertificatePoliciesOid   = "2.5.29.32";
        private const String SubjectAltNameOid        = "2.5.29.17";
        private const String NameConstraintsOid       = "2.5.29.30";

        // Policy mappings, policy constraints and inhibitAnyPolicy need a
        // policy tree, which neither library builds: refused even when not
        // marked critical.
        private static readonly String[] policyTreeExtensions = [ "2.5.29.33", "2.5.29.36", "2.5.29.54" ];

        private static readonly String[] pathExtensions = [ ExtendedKeyUsageOid, CertificatePoliciesOid, SubjectAltNameOid, NameConstraintsOid ];


        #region TryRead(Certificate, out Extensions, out ErrorResponse)

        /// <summary>
        /// Read what a path validation needs from a certificate, refusing a
        /// certificate whose names or path extensions are malformed.
        /// </summary>
        public static Boolean TryRead(X509Certificate                                 Certificate,
                                      [NotNullWhen(true)]  out COSEPathExtensions?    Extensions,
                                      [NotNullWhen(false)] out String?                ErrorResponse)
        {

            Extensions = null;

            var tbs = Certificate.CertificateStructure.TbsCertificate;

            if (!COSEDistinguishedName.TryParse(tbs.Subject, out var subject, out ErrorResponse) ||
                !COSEDistinguishedName.TryParse(tbs.Issuer,  out var issuer,  out ErrorResponse))
            {
                return false;
            }

            var result = new COSEPathExtensions {
                             Subject  = subject,
                             Issuer   = issuer
                         };

            var extensions = tbs.Extensions;

            if (extensions is not null)
            {

                try
                {

                    foreach (var oid in extensions.ExtensionOids)
                    {

                        var extension  = extensions.GetExtension(oid);
                        var id         = oid.Id;

                        if (id == BasicConstraintsOid)
                        {

                            var constraints = BasicConstraints.GetInstance(Asn1Object.FromByteArray(extension.Value.GetOctets()));
                            var pathLength  = constraints.PathLenConstraint;

                            result.IsCertificateAuthority = constraints.IsCA();

                            if (pathLength is not null)
                            {

                                if (!result.IsCertificateAuthority || pathLength.SignValue < 0 || pathLength.BitLength > 53)
                                {
                                    ErrorResponse = "Invalid pathLenConstraint in basicConstraints!";
                                    return false;
                                }

                                result.PathLength = pathLength.LongValue;

                            }

                            continue;

                        }

                        if (id == KeyUsageOid)
                            continue;

                        if (!pathExtensions.Contains(id))
                        {
                            if (extension.IsCritical || policyTreeExtensions.Contains(id))
                                result.UnsupportedExtensions.Add(id);
                            continue;
                        }

                        if (Asn1Object.FromByteArray(extension.Value.GetOctets()) is not Asn1Sequence sequence)
                        {
                            ErrorResponse = $"The X.509 extension '{id}' must be a sequence!";
                            return false;
                        }

                        if (sequence.Count == 0)
                        {
                            ErrorResponse = $"Empty X.509 extension '{id}'!";
                            return false;
                        }

                        switch (id)
                        {

                            case NameConstraintsOid:
                                if (!TryReadNameConstraints(sequence, result, out ErrorResponse))
                                    return false;
                                break;

                            case SubjectAltNameOid:
                                var names = new List<COSEGeneralName>();
                                foreach (var item in sequence)
                                {

                                    if (!TryReadGeneralName(item, false, out var name, out ErrorResponse))
                                        return false;

                                    if (name is not null)
                                        names.Add(name);

                                    else if (extension.IsCritical)
                                        result.UnsupportedExtensions.Add(id);

                                }
                                result.SubjectAltNames    = names;
                                result.HasSubjectAltName  = true;
                                break;

                            default:
                                var identifiers = new List<String>();
                                foreach (var item in sequence)
                                {

                                    String identifier;

                                    if (id == CertificatePoliciesOid)
                                    {

                                        var policy = Asn1Sequence.GetInstance(item);

                                        if (policy.Count is < 1 or > 2)
                                        {
                                            ErrorResponse = "A PolicyInformation must be an identifier and optional qualifiers!";
                                            return false;
                                        }

                                        identifier = DerObjectIdentifier.GetInstance(policy[0]).Id;

                                        if (policy.Count == 2)
                                        {
                                            Asn1Sequence.GetInstance(policy[1]);
                                            if (extension.IsCritical)
                                                result.UnsupportedExtensions.Add(id);
                                        }

                                    }
                                    else
                                        identifier = DerObjectIdentifier.GetInstance(item).Id;

                                    if (identifiers.Contains(identifier))
                                    {
                                        ErrorResponse = $"Duplicate identifier '{identifier}' in '{id}'!";
                                        return false;
                                    }

                                    identifiers.Add(identifier);

                                }
                                if (id == CertificatePoliciesOid)
                                    result.CertificatePolicies  = identifiers;
                                else
                                    result.ExtendedKeyUsage     = identifiers;
                                break;

                        }

                    }

                }
                catch (Exception e) when (e is ArgumentException or InvalidCastException or IOException or InvalidOperationException)
                {
                    ErrorResponse = $"An X.509 extension of '{Certificate.SubjectDN}' could not be read: {e.Message}";
                    return false;
                }

            }

            Extensions     = result;
            ErrorResponse  = null;
            return true;

        }

        #endregion

        #region (private) TryReadNameConstraints(Sequence, Result, out ErrorResponse)

        private static Boolean TryReadNameConstraints(Asn1Sequence                      Sequence,
                                                      COSEPathExtensions                Result,
                                                      [NotNullWhen(false)] out String?  ErrorResponse)
        {

            var permitted  = new List<COSEGeneralName>();
            var excluded   = new List<COSEGeneralName>();
            var lastTag    = -1;

            foreach (var element in Sequence)
            {

                var tagged = Asn1TaggedObject.GetInstance(element);

                if (!tagged.HasContextTag() || tagged.TagNo > 1 || tagged.TagNo <= lastTag)
                {
                    ErrorResponse = "NameConstraints hold permittedSubtrees [0] and excludedSubtrees [1], in this order!";
                    return false;
                }

                lastTag = tagged.TagNo;

                var subtrees = Asn1Sequence.GetInstance(tagged, false);

                if (subtrees.Count == 0)
                {
                    ErrorResponse = "GeneralSubtrees must not be empty!";
                    return false;
                }

                foreach (var item in subtrees)
                {

                    var subtree = Asn1Sequence.GetInstance(item);

                    // RFC 5280 fixes minimum at its DER default of zero and omits maximum.
                    if (subtree.Count != 1)
                    {
                        ErrorResponse = "A GeneralSubtree must hold its base and nothing else!";
                        return false;
                    }

                    if (!TryReadGeneralName(subtree[0], true, out var name, out ErrorResponse))
                        return false;

                    if (name is null)
                    {
                        ErrorResponse = "Unsupported GeneralName in name constraints!";
                        return false;
                    }

                    (tagged.TagNo == 0 ? permitted : excluded).Add(name);

                }

            }

            Result.PermittedSubtrees  = permitted;
            Result.ExcludedSubtrees   = excluded;
            ErrorResponse             = null;
            return true;

        }

        #endregion

        #region (private) TryReadGeneralName(Item, Constraint, out Name, out ErrorResponse)

        /// <summary>
        /// Read a GeneralName. Null with success for a form a path validation
        /// does not match (otherName, x400Address, ediPartyName, registeredID).
        /// </summary>
        private static Boolean TryReadGeneralName(Asn1Encodable                     Item,
                                                  Boolean                           Constraint,
                                                  out COSEGeneralName?              Name,
                                                  [NotNullWhen(false)] out String?  ErrorResponse)
        {

            Name           = null;
            ErrorResponse  = null;

            var tagged = Asn1TaggedObject.GetInstance(Item);

            if (!tagged.HasContextTag())
            {
                ErrorResponse = "A GeneralName must be context tagged!";
                return false;
            }

            switch (tagged.TagNo)
            {

                case GeneralName.DirectoryName:
                    if (!COSEDistinguishedName.TryParse(Asn1Sequence.GetInstance(tagged, true), out var directory, out ErrorResponse))
                        return false;
                    Name = new COSEGeneralName(COSEGeneralNameKind.Directory, null, null, directory);
                    return true;

                case GeneralName.IPAddress:
                    var address = Asn1OctetString.GetInstance(tagged, false).GetOctets();
                    if (Constraint ? address.Length is not 8 and not 32 : address.Length is not 4 and not 16)
                    {
                        ErrorResponse = "Invalid iPAddress length in GeneralName!";
                        return false;
                    }
                    Name = new COSEGeneralName(COSEGeneralNameKind.IP, null, address, null);
                    return true;

                case GeneralName.Rfc822Name:
                case GeneralName.DnsName:
                case GeneralName.UniformResourceIdentifier:
                    var octets = Asn1OctetString.GetInstance(tagged, false).GetOctets();
                    if (octets.Length == 0 || octets.Any(static octet => octet < 33 || octet > 126))
                    {
                        ErrorResponse = "Expected a non-empty ASCII GeneralName!";
                        return false;
                    }
                    Name = new COSEGeneralName(tagged.TagNo switch {
                                                   GeneralName.Rfc822Name  => COSEGeneralNameKind.Email,
                                                   GeneralName.DnsName     => COSEGeneralNameKind.DNS,
                                                   _                       => COSEGeneralNameKind.URI
                                               },
                                               Encoding.ASCII.GetString(octets),
                                               null,
                                               null);
                    return true;

                default:
                    return true;

            }

        }

        #endregion


        #region Validate(Path, At, RequiredExtendedKeyUsage, RequiredCertificatePolicy, CheckRevocation, out ErrorResponse)

        /// <summary>
        /// Validate the constraints of a complete, signature-checked path, end
        /// entity first and its trust anchor last.
        /// </summary>
        public static Boolean Validate(IReadOnlyList<X509Certificate>    Path,
                                       DateTimeOffset                    At,
                                       String?                           RequiredExtendedKeyUsage,
                                       String?                           RequiredCertificatePolicy,
                                       COSERevocationCheck?              CheckRevocation,
                                       [NotNullWhen(false)] out String?  ErrorResponse)
        {

            var purpose  = RequiredExtendedKeyUsage;
            var policy   = RequiredCertificatePolicy;

            if (policy == AnyPolicy || purpose == AnyExtendedKeyUsage)
            {
                ErrorResponse = "An application must request a specific policy or purpose OID!";
                return false;
            }

            var read = new COSEPathExtensions[Path.Count];

            for (var index = 0; index < Path.Count; index++)
            {
                if (!TryRead(Path[index], out var extensions, out ErrorResponse))
                    return false;
                read[index] = extensions;
            }

            var intermediates = 0;

            for (var index = 0; index < Path.Count; index++)
            {

                var certificate  = read[index];
                var subject      = Path[index].SubjectDN.ToString();

                if (certificate.UnsupportedExtensions.Count > 0)
                {
                    ErrorResponse = $"Unsupported X.509 extension on '{subject}': {String.Join(", ", certificate.UnsupportedExtensions)}!";
                    return false;
                }

                var usage = certificate.ExtendedKeyUsage;

                if (purpose is not null)
                {
                    if ((index == 0 && (usage is null || !usage.Contains(purpose))) ||
                        (usage is not null && !usage.Contains(purpose) && !usage.Contains(AnyExtendedKeyUsage)))
                    {
                        ErrorResponse = $"Certificate '{subject}' does not permit extendedKeyUsage '{purpose}'!";
                        return false;
                    }
                }
                else if (usage is not null && !usage.Contains(AnyExtendedKeyUsage))
                {
                    ErrorResponse = $"Certificate '{subject}' restricts extendedKeyUsage. Specify RequiredExtendedKeyUsage!";
                    return false;
                }

                if (policy is not null && (index == 0 || index < Path.Count - 1) &&
                    (certificate.CertificatePolicies is null || !certificate.CertificatePolicies.Contains(policy)))
                {
                    ErrorResponse = $"Certificate '{subject}' does not assert certificate policy '{policy}'!";
                    return false;
                }

                if (certificate.PathLength is Int64 limit && intermediates > limit)
                {
                    ErrorResponse = $"Certificate '{subject}' exceeds its pathLenConstraint of {limit}!";
                    return false;
                }

                if (certificate.HasNameConstraints)
                {

                    if (!certificate.IsCertificateAuthority)
                    {
                        ErrorResponse = "Only a CA may impose name constraints!";
                        return false;
                    }

                    for (var child = 0; child < index; child++)
                    {

                        var below = read[child];

                        // Self-issued intermediates are exempt, the end entity never.
                        if (child != 0 && below.IsSelfIssued)
                            continue;

                        if (!PermitsNames(certificate, below))
                        {
                            ErrorResponse = $"Certificate '{Path[child].SubjectDN}' violates name constraints of '{subject}'!";
                            return false;
                        }

                    }

                }

                if (index > 0 && !certificate.IsSelfIssued)
                    intermediates++;

            }

            if (CheckRevocation is not null)
            {
                for (var index = 0; index < Path.Count - 1; index++)
                {

                    COSERevocationStatus status;

                    try
                    {
                        status = CheckRevocation(Path[index], Path[index + 1], At);
                    }
                    catch
                    {
                        ErrorResponse = $"Revocation check failed for '{Path[index].SubjectDN}'!";
                        return false;
                    }

                    if (status != COSERevocationStatus.Good)
                    {
                        ErrorResponse = $"Revocation status for '{Path[index].SubjectDN}' is {(status == COSERevocationStatus.Revoked ? "revoked" : "unknown")}!";
                        return false;
                    }

                }
            }

            ErrorResponse = null;
            return true;

        }

        #endregion

        #region (private) PermitsNames(Issuer, Certificate)

        /// <summary>
        /// Whether the name constraints of one issuer accept every name of a
        /// certificate below it: its supported alternative names, its subject
        /// as a directoryName, and - only without subjectAltName - the email
        /// addresses in its subject.
        /// </summary>
        private static Boolean PermitsNames(COSEPathExtensions Issuer, COSEPathExtensions Certificate)
        {

            var names = new List<COSEGeneralName>(Certificate.SubjectAltNames);

            if (!Certificate.Subject.IsEmpty)
                names.Add(new COSEGeneralName(COSEGeneralNameKind.Directory, null, null, Certificate.Subject));

            if (!Certificate.HasSubjectAltName)
            {
                foreach (var (oid, value) in Certificate.Subject.Attributes)
                {
                    if (oid == EmailAddress)
                        names.Add(new COSEGeneralName(COSEGeneralNameKind.Email, value, null, null));
                }
            }

            foreach (var name in names)
            {

                var permitted  = Issuer.PermittedSubtrees!.Where(each => each.Kind == name.Kind).ToArray();
                var excluded   = Issuer.ExcludedSubtrees!. Where(each => each.Kind == name.Kind).ToArray();

                if (permitted.Length == 0 && excluded.Length == 0)
                    continue;

                if (name.Kind == COSEGeneralNameKind.URI)
                {
                    var host = HostOf(name.Text!);
                    if (String.IsNullOrEmpty(host) || host.StartsWith('[') || host.All(static c => Char.IsAsciiDigit(c) || c == '.'))
                        return false;
                }

                if (name.Kind == COSEGeneralNameKind.Email && !Regex.IsMatch(name.Text!, "^[^@]+@[^@]+$"))
                    return false;

                if (excluded.Any(each => Matches(name, each)) ||
                    (permitted.Length > 0 && !permitted.Any(each => Matches(name, each))))
                {
                    return false;
                }

            }

            return true;

        }

        #endregion

        #region (private) Matches(Name, Base)

        private static Boolean Matches(COSEGeneralName Name, COSEGeneralName Base)
        {

            if (Name.Kind == COSEGeneralNameKind.Directory && Base.Kind == COSEGeneralNameKind.Directory)
                return Name.Directory!.IsWithin(Base.Directory!);

            if (Name.Kind == COSEGeneralNameKind.IP && Base.Kind == COSEGeneralNameKind.IP)
            {

                var address  = Name.Bytes!;
                var size     = address.Length;

                if (Base.Bytes!.Length != size * 2)
                    return false;

                for (var i = 0; i < size; i++)
                {
                    if (((address[i] ^ Base.Bytes[i]) & Base.Bytes[size + i]) != 0)
                        return false;
                }

                return true;

            }

            if (Name.Kind != Base.Kind || Name.Text is null || Base.Text is null)
                return false;

            var constraint  = Base.Text.ToLowerInvariant();
            var host        = Name.Text.ToLowerInvariant();

            if (Name.Kind == COSEGeneralNameKind.Email)
            {

                var at = host.LastIndexOf('@');

                if (constraint.Contains('@'))
                    return Name.Text[..at] == Base.Text[..Base.Text.LastIndexOf('@')] &&
                           host[at..]      == constraint[constraint.LastIndexOf('@')..];

                host = host[(at + 1)..];

            }

            if (Name.Kind == COSEGeneralNameKind.URI)
                host = (HostOf(Name.Text) ?? "").ToLowerInvariant();

            if (host.EndsWith('.'))
                host = host[..^1];

            if (constraint.StartsWith('.'))
                return host.EndsWith(constraint, StringComparison.Ordinal);

            return host == constraint ||
                   (Name.Kind == COSEGeneralNameKind.DNS && host.EndsWith("." + constraint, StringComparison.Ordinal));

        }

        #endregion

        #region (private) HostOf(URI)

        private static String? HostOf(String URI)

            => System.Uri.TryCreate(URI, UriKind.Absolute, out var uri)
                   ? uri.Host
                   : null;

        #endregion

    }

}
