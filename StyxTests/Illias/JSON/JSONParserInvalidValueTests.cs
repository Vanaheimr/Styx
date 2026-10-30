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

using Newtonsoft.Json.Linq;

using org.GraphDefined.Vanaheimr.Illias;

#endregion

namespace org.GraphDefined.Vanaheimr.Styx.UnitTests.Illias
{

    /// <summary>
    /// Unit tests for present-but-invalid property values: An optional parser
    /// must report them as "present + ErrorResponse" (callers check the error
    /// only when the property was found), a mandatory parser must fail, and
    /// no parser may silently drop or coerce the value.
    /// </summary>
    [TestFixture]
    public class JSONParserInvalidValueTests
    {

        #region (private) Item

        private sealed record Item(String Name)
        {

            public static Boolean TryParse(JObject                           JSON,
                                           [NotNullWhen(true)]  out Item?    Item,
                                           [NotNullWhen(false)] out String?  ErrorResponse)
            {

                if (JSON.ParseMandatoryText("name", "item name", out var name, out ErrorResponse))
                {
                    Item = new Item(name);
                    return true;
                }

                Item = null;
                return false;

            }

        }

        #endregion

        #region (private) UpperCaseParser(Input, out Result)

        private static Boolean UpperCaseParser(String Input, [NotNullWhen(true)] out String? Result)
        {
            Result = Input.ToUpper();
            return true;
        }

        #endregion


        #region ParseOptionalJSON_NotAnObject_ReturnsTrueAndError()

        [Test]
        public void ParseOptionalJSON_NotAnObject_ReturnsTrueAndError()
        {

            var json  = JObject.Parse("""{ "item": "not-an-object" }""");

            var found = json.ParseOptionalJSON("item",
                                               "the item",
                                               Item.TryParse,
                                               out Item? item,
                                               out var   errorResponse);

            Assert.That(found,         Is.True);
            Assert.That(item,          Is.Null);
            Assert.That(errorResponse, Is.Not.Null);

        }

        #endregion

        #region ParseOptionalJSON_InvalidObject_ReturnsTrueAndError()

        [Test]
        public void ParseOptionalJSON_InvalidObject_ReturnsTrueAndError()
        {

            var json  = JObject.Parse("""{ "item": { "other": "value" } }""");

            var found = json.ParseOptionalJSON("item",
                                               "the item",
                                               Item.TryParse,
                                               out Item? item,
                                               out var   errorResponse);

            Assert.That(found,         Is.True);
            Assert.That(errorResponse, Is.Not.Null);

        }

        #endregion

        #region ParseOptionalJSON_Missing_ReturnsFalseWithoutError()

        [Test]
        public void ParseOptionalJSON_Missing_ReturnsFalseWithoutError()
        {

            var json  = JObject.Parse("""{ "other": "value" }""");

            var found = json.ParseOptionalJSON("item",
                                               "the item",
                                               Item.TryParse,
                                               out Item? item,
                                               out var   errorResponse);

            Assert.That(found,         Is.False);
            Assert.That(item,          Is.Null);
            Assert.That(errorResponse, Is.Null);

        }

        #endregion


        #region ParseOptional_IdWithTryParser_ObjectValue_ReturnsTrueAndError()

        [Test]
        public void ParseOptional_IdWithTryParser_ObjectValue_ReturnsTrueAndError()
        {

            // Must not hand the JSON text of the object to the identifier parser!
            var json  = JObject.Parse("""{ "id": { "not": "a string" } }""");

            var found = json.ParseOptional("id",
                                           "the identification",
                                           System_Id.TryParse,
                                           out System_Id value,
                                           out var       errorResponse);

            Assert.That(found,         Is.True);
            Assert.That(errorResponse, Is.Not.Null);

        }

        #endregion

        #region ParseOptional_IdWithNullableMapper_ArrayValue_ReturnsTrueAndError()

        [Test]
        public void ParseOptional_IdWithNullableMapper_ArrayValue_ReturnsTrueAndError()
        {

            var json  = JObject.Parse("""{ "id": [ "a", "b" ] }""");

            var found = json.ParseOptional("id",
                                           "the identification",
                                           System_Id.TryParse,
                                           out System_Id? value,
                                           out var        errorResponse);

            Assert.That(found,         Is.True);
            Assert.That(value,         Is.Null);
            Assert.That(errorResponse, Is.Not.Null);

        }

        #endregion

        #region ParseOptional_JSONValuedType_ObjectValue_IsStillAccepted()

        [Test]
        public void ParseOptional_JSONValuedType_ObjectValue_IsStillAccepted()
        {

            // I18NString parses the JSON text of its object representation!
            var json  = JObject.Parse("""{ "description": { "de": "Hallo Welt" } }""");

            var found = json.ParseOptional("description",
                                           "the description",
                                           I18NString.TryParse,
                                           out I18NString? value,
                                           out var         errorResponse);

            Assert.That(found,         Is.True);
            Assert.That(errorResponse, Is.Null);
            Assert.That(value,         Is.Not.Null);

        }

        #endregion

        #region ParseOptional_WithTryParser_NumberValue_IsStillAccepted()

        [Test]
        public void ParseOptional_WithTryParser_NumberValue_IsStillAccepted()
        {

            var json  = JObject.Parse("""{ "code": 42 }""");

            var found = json.ParseOptional("code",
                                           "the code",
                                           UpperCaseParser,
                                           out String? value,
                                           out var     errorResponse);

            Assert.That(found,         Is.True);
            Assert.That(value,         Is.EqualTo("42"));
            Assert.That(errorResponse, Is.Null);

        }

        #endregion

        #region ParseOptional_WithNullableMapper_InvalidText_ReturnsTrueAndError()

        [Test]
        public void ParseOptional_WithNullableMapper_InvalidText_ReturnsTrueAndError()
        {

            Func<String, Int32?> mapper = text => Int32.TryParse(text, out var number) ? number : null;

            var json  = JObject.Parse("""{ "number": "not-a-number" }""");

            var found = json.ParseOptional("number",
                                           "the number",
                                           mapper,
                                           out Int32? value,
                                           out var    errorResponse);

            Assert.That(found,         Is.True);
            Assert.That(value,         Is.Null);
            Assert.That(errorResponse, Is.Not.Null);

        }

        #endregion


        #region ParseMandatoryHashSet_WithTryParser_NonStringElement_ReturnsFalseAndError()

        [Test]
        public void ParseMandatoryHashSet_WithTryParser_NonStringElement_ReturnsFalseAndError()
        {

            var json    = JObject.Parse("""{ "codes": [ "de", { "not": "a string" } ] }""");

            var success = json.ParseMandatoryHashSet("codes",
                                                     "the codes",
                                                     UpperCaseParser,
                                                     out HashSet<String> codes,
                                                     out var             errorResponse);

            Assert.That(success,       Is.False);
            Assert.That(errorResponse, Is.Not.Null);

        }

        #endregion

        #region ParseMandatoryHashSet_WithJObjectParser_NonObjectElement_ReturnsFalseAndError()

        [Test]
        public void ParseMandatoryHashSet_WithJObjectParser_NonObjectElement_ReturnsFalseAndError()
        {

            var json    = JObject.Parse("""{ "items": [ { "name": "a" }, "not-an-object" ] }""");

            var success = json.ParseMandatoryHashSet("items",
                                                     "the items",
                                                     Item.TryParse,
                                                     out HashSet<Item> items,
                                                     out var           errorResponse);

            Assert.That(success,       Is.False);
            Assert.That(errorResponse, Is.Not.Null);

        }

        #endregion

        #region GetOptional_Texts_NonStringElement_ReturnsTrueAndError()

        [Test]
        public void GetOptional_Texts_NonStringElement_ReturnsTrueAndError()
        {

            var json  = JObject.Parse("""{ "keys": [ "a", { "not": "a string" } ] }""");

            var found = json.GetOptional("keys",
                                         "the keys",
                                         out IEnumerable<String> keys,
                                         out var                 errorResponse);

            Assert.That(found,         Is.True);
            Assert.That(errorResponse, Is.Not.Null);

        }

        #endregion

        #region GetOptional_Texts_Valid_ReturnsAllValues()

        [Test]
        public void GetOptional_Texts_Valid_ReturnsAllValues()
        {

            var json  = JObject.Parse("""{ "keys": [ "a", "b" ] }""");

            var found = json.GetOptional("keys",
                                         "the keys",
                                         out IEnumerable<String> keys,
                                         out var                 errorResponse);

            Assert.That(found,         Is.True);
            Assert.That(keys,          Is.EqualTo(new[] { "a", "b" }));
            Assert.That(errorResponse, Is.Null);

        }

        #endregion

    }

}
