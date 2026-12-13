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
using System.Text.Json;
using System.Text.Unicode;
using System.Buffers;
using System.Text.Json.Nodes;
using System.Text.Encodings.Web;
using System.Numerics;
using System.Globalization;
using System.Security.Cryptography;

using Newtonsoft.Json.Linq;

using Org.BouncyCastle.Security;
using Org.BouncyCastle.Crypto.Parameters;

#endregion

namespace org.GraphDefined.Vanaheimr.Illias
{

    /// <summary>
    /// Deterministic RFC 8259 JSON serialization for signature input.
    /// </summary>
    /// <remarks>
    /// Objects are emitted with ordinally sorted property names, arrays keep their
    /// original order, and no insignificant whitespace is written. This is meant
    /// as a stable JSON byte representation; it is intentionally strict about
    /// values which are not representable as RFC 8259 JSON.
    /// </remarks>
    public static class CanonicalJSON
    {

        private static readonly JsonWriterOptions writerOptions = new() {
            Indented  = false,
            Encoder   = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };


        #region Serialize(Token)

        public static String Serialize(JToken Token)

            => WithThreadWriter(Token, written => Encoding.UTF8.GetString(written));

        #endregion

        #region Serialize(JSONObject)

        public static String Serialize(JObject JSONObject)

            => Serialize((JToken) JSONObject);

        #endregion

        #region Serialize(JSONArray)

        public static String Serialize(JArray JSONArray)

            => Serialize((JToken) JSONArray);

        #endregion

        #region Serialize(JSONDocument)

        public static String Serialize(JsonDocument JSONDocument)

            => Serialize(JSONDocument.RootElement);

        #endregion

        #region Serialize(JSONElement)

        public static String Serialize(JsonElement JSONElement)
        {

            using var stream = new MemoryStream();

            using (var writer = new Utf8JsonWriter(stream, writerOptions))
            {
                WriteJsonElement(writer, JSONElement);
            }

            return Encoding.UTF8.GetString(stream.ToArray());

        }

        #endregion

        #region Serialize(JSONNode)

        public static String Serialize(JsonNode? JSONNode)
        {

            if (JSONNode is null)
                return "null";

            using var document = JsonDocument.Parse(JSONNode.ToJsonString());
            return Serialize(document);

        }

        #endregion


        #region Write(Stream, Token)

        /// <summary>
        /// Write the canonical JSON of the given token to the given stream, as Serialize() makes it, without making it
        /// a string or an array first: also a JSON longer than a string or an array may be, e.g. a snapshot of a large
        /// roaming network. The stream is flushed, not closed.
        /// </summary>
        /// <param name="Stream">A stream to write to.</param>
        /// <param name="Token">The JSON.</param>
        public static void Write(Stream  Stream,
                                 JToken  Token)
        {

            using var writer = new Utf8JsonWriter(Stream, writerOptions);

            WriteNewtonsoftToken(writer, Token);

            writer.Flush();

        }

        #endregion


        #region ToUTF8Bytes(Token)

        /// <summary>
        /// The UTF-8 bytes of Serialize(Token), written once: not made a string and encoded again.
        /// </summary>
        /// <param name="Token">The JSON.</param>
        public static Byte[] ToUTF8Bytes(JToken Token)

            // Serialize(Token) reads the bytes written as UTF-8: an ill-formed sequence would become U+FFFD there.
            => WithThreadWriter(Token, written => Utf8.IsValid(written)
                                                      ? written.ToArray()
                                                      : Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(written)));

        #endregion

        #region ToUTF8Bytes(JSONDocument)

        public static Byte[] ToUTF8Bytes(JsonDocument JSONDocument)

            => Encoding.UTF8.GetBytes(Serialize(JSONDocument));

        #endregion

        #region ToUTF8Bytes(JSONElement)

        public static Byte[] ToUTF8Bytes(JsonElement JSONElement)

            => Encoding.UTF8.GetBytes(Serialize(JSONElement));

        #endregion

        #region ToUTF8Bytes(JSONNode)

        public static Byte[] ToUTF8Bytes(JsonNode? JSONNode)

            => Encoding.UTF8.GetBytes(Serialize(JSONNode));

        #endregion


        #region (private) WithThreadWriter(Token, Result)

        private delegate T WrittenBytes<T>(ReadOnlySpan<Byte> Written);

        /// <summary>
        /// The buffer and the writer of this thread, kept between calls, taken while one writes: a call while another one
        /// writes makes its own. A buffer which grew above KeptBufferSize is not kept.
        /// </summary>
        [ThreadStatic] private static ArrayBufferWriter<Byte>?  threadBuffer;
        [ThreadStatic] private static Utf8JsonWriter?           threadWriter;

        private const Int32 KeptBufferSize = 1 << 20;

        /// <summary>
        /// Write the canonical JSON of the given token into the buffer of this thread, and make the result of what is
        /// written: many small JSONs, e.g. the leaves whose ETags are calculated, are written without a stream, an array
        /// growing for each of them and a string between.
        /// </summary>
        private static T WithThreadWriter<T>(JToken           Token,
                                             WrittenBytes<T>  Result)
        {

            var buffer    = threadBuffer ?? new ArrayBufferWriter<Byte>(4096);
            var writer    = threadWriter;

            threadBuffer  = null;
            threadWriter  = null;

            if (writer is null)
                writer = new Utf8JsonWriter(buffer, writerOptions);
            else
                writer.Reset(buffer);

            try
            {

                WriteNewtonsoftToken(writer, Token);

                writer.Flush();

                return Result(buffer.WrittenSpan);

            }
            finally
            {

                if (buffer.Capacity <= KeptBufferSize)
                {
                    buffer.ResetWrittenCount();
                    threadBuffer = buffer;
                    threadWriter = writer;
                }
                else
                    writer.Dispose();

            }

        }

        #endregion


        #region WriteNewtonsoftToken(Writer, Token)

        /// <summary>
        /// What a writer may hold before it is flushed to its stream: a writer flushes only when told to.
        /// </summary>
        private const Int32 FlushAbove = 1 << 20;

        private static void WriteNewtonsoftToken(Utf8JsonWriter Writer, JToken Token)
        {

            if (Writer.BytesPending > FlushAbove)
                Writer.Flush();

            switch (Token.Type)
            {

                case JTokenType.Object:
                    Writer.WriteStartObject();
                    String? previous = null;
                    foreach (var (name, value) in ((JObject) Token).Properties().
                                                       Select (property => (Name: WellFormed(property.Name), property.Value)).
                                                       OrderBy(property => property.Name, StringComparer.Ordinal))
                    {

                        // Two names alike as written, e.g. "\uD800" and "\uDC00", both U+FFFD.
                        if (name == previous)
                            throw new NotSupportedException($"The property '{name}' is named twice and can not be represented as canonical RFC 8259 JSON.");

                        previous = name;
                        Writer.WritePropertyName(name);
                        WriteNewtonsoftToken(Writer, value);

                    }
                    Writer.WriteEndObject();
                    break;

                case JTokenType.Array:
                    Writer.WriteStartArray();
                    foreach (var item in (JArray) Token)
                        WriteNewtonsoftToken(Writer, item);
                    Writer.WriteEndArray();
                    break;

                case JTokenType.Property:
                    var jProperty = (JProperty) Token;
                    Writer.WritePropertyName(WellFormed(jProperty.Name));
                    WriteNewtonsoftToken(Writer, jProperty.Value);
                    break;

                case JTokenType.Integer:
                case JTokenType.Float:
                case JTokenType.String:
                case JTokenType.Boolean:
                case JTokenType.Null:
                case JTokenType.Date:
                case JTokenType.Bytes:
                    WriteNewtonsoftValue(Writer, (JValue) Token);
                    break;

                default:
                    throw new NotSupportedException($"JToken type '{Token.Type}' can not be represented as canonical RFC 8259 JSON.");

            }

        }

        #endregion

        #region WriteNewtonsoftValue(Writer, Value)

        private static void WriteNewtonsoftValue(Utf8JsonWriter Writer, JValue Value)
        {

            var value = Value.Value;

            if (value is null || Value.Type == JTokenType.Null)
            {
                Writer.WriteNullValue();
                return;
            }

            switch (Value.Type)
            {

                case JTokenType.Boolean:
                    Writer.WriteBooleanValue(Convert.ToBoolean(value, CultureInfo.InvariantCulture));
                    break;

                case JTokenType.String:
                    Writer.WriteStringValue(WellFormed(Convert.ToString(value, CultureInfo.InvariantCulture)!));
                    break;

                case JTokenType.Integer:
                    WriteIntegerValue(Writer, value);
                    break;

                case JTokenType.Float:
                    WriteFloatValue(Writer, value);
                    break;

                case JTokenType.Date:
                    Writer.WriteStringValue(value switch {
                        DateTimeOffset dateTimeOffset  => dateTimeOffset.ToString("o", CultureInfo.InvariantCulture),
                        DateTime       dateTime        => dateTime.      ToString("o", CultureInfo.InvariantCulture),
                        _                              => Convert.ToString(value, CultureInfo.InvariantCulture)
                    });
                    break;

                case JTokenType.Bytes:
                    Writer.WriteStringValue(Convert.ToBase64String((Byte[]) value));
                    break;

                default:
                    throw new NotSupportedException($"JValue type '{Value.Type}' can not be represented as canonical RFC 8259 JSON.");

            }

        }

        #endregion

        #region (private static) WellFormed(Text)

        /// <summary>
        /// The given string, an unpaired surrogate in it U+FFFD, as canonical JSON writes it (section 2.3): written as
        /// the character, as UTF-8, not as an escape, and sorted as U+FFFD (section 2.1). A surrogate pair stays the
        /// character it encodes. The writer itself would write the escape "�" instead.
        /// </summary>
        /// <param name="Text">A string.</param>
        private static String WellFormed(String Text)
        {

            if (Text.AsSpan().IndexOfAnyInRange('\uD800', '\uDFFF') < 0)
                return Text;

            var chars = Text.ToCharArray();

            for (var i = 0; i < chars.Length; i++)
            {

                if (Char.IsHighSurrogate(chars[i]) && i + 1 < chars.Length && Char.IsLowSurrogate(chars[i + 1]))
                    i++;

                else if (Char.IsSurrogate(chars[i]))
                    chars[i] = '�';

            }

            return new String(chars);

        }

        #endregion

        #region WriteJsonElement(Writer, Element)

        private static void WriteJsonElement(Utf8JsonWriter Writer, JsonElement Element)
        {

            switch (Element.ValueKind)
            {

                case JsonValueKind.Object:
                    Writer.WriteStartObject();
                    foreach (var property in Element.EnumerateObject().OrderBy(property => property.Name, StringComparer.Ordinal))
                    {
                        Writer.WritePropertyName(property.Name);
                        WriteJsonElement(Writer, property.Value);
                    }
                    Writer.WriteEndObject();
                    break;

                case JsonValueKind.Array:
                    Writer.WriteStartArray();
                    foreach (var item in Element.EnumerateArray())
                        WriteJsonElement(Writer, item);
                    Writer.WriteEndArray();
                    break;

                case JsonValueKind.String:
                    Writer.WriteStringValue(Element.GetString());
                    break;

                case JsonValueKind.Number:
                    Writer.WriteRawValue(Element.GetRawText(), skipInputValidation: false);
                    break;

                case JsonValueKind.True:
                    Writer.WriteBooleanValue(true);
                    break;

                case JsonValueKind.False:
                    Writer.WriteBooleanValue(false);
                    break;

                case JsonValueKind.Null:
                    Writer.WriteNullValue();
                    break;

                default:
                    throw new NotSupportedException($"JsonElement value kind '{Element.ValueKind}' can not be represented as canonical RFC 8259 JSON.");

            }

        }

        #endregion

        #region WriteIntegerValue(Writer, Value)

        private static void WriteIntegerValue(Utf8JsonWriter Writer, Object Value)
        {

            switch (Value)
            {

                case SByte sByteValue:
                    Writer.WriteNumberValue(sByteValue);
                    break;

                case Byte byteValue:
                    Writer.WriteNumberValue(byteValue);
                    break;

                case Int16 int16Value:
                    Writer.WriteNumberValue(int16Value);
                    break;

                case UInt16 uint16Value:
                    Writer.WriteNumberValue(uint16Value);
                    break;

                case Int32 int32Value:
                    Writer.WriteNumberValue(int32Value);
                    break;

                case UInt32 uint32Value:
                    Writer.WriteNumberValue(uint32Value);
                    break;

                case Int64 int64Value:
                    Writer.WriteNumberValue(int64Value);
                    break;

                case UInt64 uint64Value:
                    Writer.WriteRawValue(uint64Value.ToString(CultureInfo.InvariantCulture), skipInputValidation: false);
                    break;

                case BigInteger bigIntegerValue:
                    Writer.WriteRawValue(bigIntegerValue.ToString(CultureInfo.InvariantCulture), skipInputValidation: false);
                    break;

                default:
                    Writer.WriteRawValue(Convert.ToString(Value, CultureInfo.InvariantCulture)!, skipInputValidation: false);
                    break;

            }

        }

        #endregion

        #region WriteFloatValue(Writer, Value)

        private static void WriteFloatValue(Utf8JsonWriter Writer, Object Value)
        {

            switch (Value)
            {

                case Decimal decimalValue:
                    Writer.WriteNumberValue(decimalValue);
                    break;

                case Double doubleValue:
                    if (!Double.IsFinite(doubleValue))
                        throw new NotSupportedException("Non-finite floating point values can not be represented as RFC 8259 JSON.");
                    Writer.WriteNumberValue(doubleValue);
                    break;

                case Single singleValue:
                    if (!Single.IsFinite(singleValue))
                        throw new NotSupportedException("Non-finite floating point values can not be represented as RFC 8259 JSON.");
                    Writer.WriteNumberValue(singleValue);
                    break;

                default:
                    Writer.WriteRawValue(Convert.ToString(Value, CultureInfo.InvariantCulture)!, skipInputValidation: false);
                    break;

            }

        }

        #endregion



        #region Sign_ECDSA_SHA256 (Plaintext, PrivateKey)

        public static Byte[] Sign_ECDSA_SHA256(String                  Plaintext,
                                               ECPrivateKeyParameters  PrivateKey)
        {

            var sha256Hash  = SHA256.HashData(Plaintext.ToUTF8Bytes());

            var signer      = SignerUtilities.GetSigner("NONEwithECDSA");
            signer.Init(true, PrivateKey);
            signer.BlockUpdate(sha256Hash, 0, sha256Hash.Length);

            return signer.GenerateSignature();

        }

        #endregion

        #region Sign_ECDSA_SHA512 (Plaintext, PrivateKey)

        public static Byte[] Sign_ECDSA_SHA512(String                  Plaintext,
                                               ECPrivateKeyParameters  PrivateKey)
        {

            var sha256Hash  = SHA512.HashData(Plaintext.ToUTF8Bytes());

            var signer      = SignerUtilities.GetSigner("NONEwithECDSA");
            signer.Init(true, PrivateKey);
            signer.BlockUpdate(sha256Hash, 0, sha256Hash.Length);

            return signer.GenerateSignature();

        }

        #endregion

    }

}
