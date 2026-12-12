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

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

#endregion

namespace org.GraphDefined.Vanaheimr.Illias.Tests
{

    /// <summary>
    /// The JSON of a timestamped value, written when it is asked for.
    /// </summary>
    [TestFixture]
    public class Timestamped_Tests
    {

        private static readonly DateTimeOffset Timestamp = new (2026, 10, 11,  14, 5, 6, 789,  TimeSpan.FromHours(2));


        #region ToJSON_writes_its_timestamp_and_its_value()

        /// <summary>
        /// Its timestamp in UTC to the millisecond; a number as a number, any other value as its text.
        /// </summary>
        [Test]
        public void ToJSON_writes_its_timestamp_and_its_value()
        {

            using (Assert.EnterMultipleScope())
            {

                Assert.That(new Timestamped<Int32>  (Timestamp, 42).    ToJSON().ToString(Formatting.None),  Is.EqualTo("""{"timestamp":"2026-10-11T12:05:06.789Z","value":42}"""));
                Assert.That(new Timestamped<Decimal>(Timestamp, 1.5m).  ToJSON().ToString(Formatting.None),  Is.EqualTo("""{"timestamp":"2026-10-11T12:05:06.789Z","value":1.5}"""));
                Assert.That(new Timestamped<String> (Timestamp, "on").  ToJSON().ToString(Formatting.None),  Is.EqualTo("""{"timestamp":"2026-10-11T12:05:06.789Z","value":"on"}"""));
                Assert.That(new Timestamped<Boolean>(Timestamp, true).  ToJSON().ToString(Formatting.None),  Is.EqualTo("""{"timestamp":"2026-10-11T12:05:06.789Z","value":"True"}"""));

            }

        }

        #endregion

        #region ToJSON_writes_a_new_object_each_time()

        /// <summary>
        /// Its JSON is written anew each time: a change of one does not change the value, nor the JSON written next.
        /// </summary>
        [Test]
        public void ToJSON_writes_a_new_object_each_time()
        {

            var timestamped  = new Timestamped<Int32>(Timestamp, 42);
            var first        = timestamped.ToJSON();

            first["value"]   = 43;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(timestamped.ToJSON(),                       Is.Not.SameAs(first));
                Assert.That(timestamped.ToJSON()["value"]!.Value<Int32>(),  Is.EqualTo(42));
                Assert.That(timestamped.Value,                          Is.EqualTo(42));
            }

        }

        #endregion

    }

}
