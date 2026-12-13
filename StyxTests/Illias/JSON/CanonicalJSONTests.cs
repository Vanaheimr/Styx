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

using Newtonsoft.Json.Linq;

using org.GraphDefined.Vanaheimr.Illias;

#endregion

namespace org.GraphDefined.Vanaheimr.Illias.Tests
{

    [TestFixture]
    public class CanonicalJSONTests
    {

        #region Newtonsoft_JSON_objects_are_sorted_recursively()

        [Test]
        public void Newtonsoft_JSON_objects_are_sorted_recursively()
        {

            var json = new JObject(
                           new JProperty("z", JValue.CreateNull()),
                           new JProperty("b", 1),
                           new JProperty("a", new JObject(
                               new JProperty("d", true),
                               new JProperty("c", new JArray(3, 2, 1))
                           ))
                       );

            Assert.That(
                CanonicalJSON.Serialize(json),
                Is.EqualTo("{\"a\":{\"c\":[3,2,1],\"d\":true},\"b\":1,\"z\":null}")
            );

        }

        #endregion

        #region System_Text_JSON_matches_Newtonsoft_JSON()

        [Test]
        public void System_Text_JSON_matches_Newtonsoft_JSON()
        {

            var newtonsoftJSON = new JObject(
                                     new JProperty("b", 1),
                                     new JProperty("a", new JArray(
                                         new JObject(
                                             new JProperty("y", false),
                                             new JProperty("x", "hello")
                                         )
                                     ))
                                 );

            using var systemTextJSON = JsonDocument.Parse(
                                           "{\"b\":1,\"a\":[{\"y\":false,\"x\":\"hello\"}]}"
                                       );

            Assert.That(
                CanonicalJSON.Serialize(systemTextJSON),
                Is.EqualTo(CanonicalJSON.Serialize(newtonsoftJSON))
            );

        }

        #endregion

        #region Newtonsoft_dates_are_written_as_JSON_strings()

        [Test]
        public void Newtonsoft_dates_are_written_as_JSON_strings()
        {

            var timestamp = DateTimeOffset.Parse("2026-05-30T13:15:35.7422032+00:00");
            var json      = new JObject(
                                new JProperty("timestamp", timestamp)
                            );

            Assert.That(
                CanonicalJSON.Serialize(json),
                Is.EqualTo("{\"timestamp\":\"2026-05-30T13:15:35.7422032+00:00\"}")
            );

        }

        #endregion

        #region Written_to_a_stream_it_is_the_canonical_JSON()

        [Test]
        public void Written_to_a_stream_it_is_the_canonical_JSON()
        {

            // Larger than what a writer holds before it flushes to the stream, and nested, with text of every kind.
            var json = new JObject(
                           new JProperty("z", new JArray(Enumerable.Range(0, 20_000).Select(i => new JObject(
                                                  new JProperty("name",   $"Ladepark Düsseldorf \"{i}\" é中"),
                                                  new JProperty("value",  i * 1.5m),
                                                  new JProperty("items",  new JArray(i, true, JValue.CreateNull()))
                                              )))),
                           new JProperty("a", "first")
                       );

            using var stream = new MemoryStream();

            CanonicalJSON.Write(stream, json);

            Assert.That(stream.Length,    Is.GreaterThan(1 << 20));
            Assert.That(stream.ToArray(), Is.EqualTo(CanonicalJSON.ToUTF8Bytes(json)));

        }

        #endregion

        #region As_bytes_it_is_the_canonical_JSON_in_UTF8()

        /// <summary>
        /// ToUTF8Bytes() gives the UTF-8 bytes of Serialize(): for JSON of every kind, one after the other on one thread,
        /// after a refused one, and for a JSON larger than the buffer a thread keeps.
        /// </summary>
        [Test]
        public void As_bytes_it_is_the_canonical_JSON_in_UTF8()
        {

            var large   = new JArray(Enumerable.Range(0, 20_000).Select(index => new JObject(new JProperty("n", index), new JProperty("t", new String('x', 64)))));

            var tokens  = new JToken[] {
                              new JObject(new JProperty("z", 1), new JProperty("a", new JArray("ä", "€", "\uD834\uDD1E", 1.5, true, JValue.CreateNull()))),
                              new JValue("lone \uD800 surrogate"),
                              new JValue("lone \uDC00 low surrogate"),
                              new JValue("\u2028 and \u0000 and \""),
                              JValue.CreateNull(),
                              new JArray(),
                              large,
                              new JObject(new JProperty("after", "the large one"))
                          };

            using (Assert.EnterMultipleScope())
            {

                foreach (var token in tokens)
                    Assert.That(CanonicalJSON.ToUTF8Bytes(token), Is.EqualTo(Encoding.UTF8.GetBytes(CanonicalJSON.Serialize(token))), token.Type.ToString());

                Assert.That(() => CanonicalJSON.ToUTF8Bytes(new JValue(Double.NaN)), Throws.Exception);

                Assert.That(Encoding.UTF8.GetString(CanonicalJSON.ToUTF8Bytes(tokens[0])), Is.EqualTo(CanonicalJSON.Serialize(tokens[0])), "after a refused one");

            }

        }

        #endregion

    }

}
