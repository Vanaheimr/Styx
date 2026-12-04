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

using org.GraphDefined.Vanaheimr.Styx.Arrows;

#endregion

namespace org.GraphDefined.Vanaheimr.Styx.Tests.Arrows
{

    [TestFixture]
    public class SniperTests
    {

        [Test]
        public async Task StartToFireAsync_EmitsAllEnumerableItemsAndCompletes()
        {

            var received  = new List<Int32>();
            var started   = false;
            var completed = false;

            using var sniper = new Sniper<Int32>([10, 20, 30]) {
                Interval = TimeSpan.FromMilliseconds(5)
            };

            sniper.OnStarted      += (sender, ts, id, _) => started   = true;
            sniper.OnNotification += (id, value)         => received.Add(value);
            sniper.OnCompleted    += (sender, ts, id, _) => completed = true;

            await sniper.StartToFireAsync();

            Assert.That(started,   Is.True);
            Assert.That(completed, Is.True);
            Assert.That(received,  Is.EqualTo(new[] { 10, 20, 30 }));

        }

        [Test]
        public async Task StartToFireAsync_FuncSource_StopsCleanlyOnCancellation()
        {

            var counter   = 0;
            var received  = new List<Int32>();
            var hadError  = false;
            var completed = false;

            using var cts    = new CancellationTokenSource();
            using var sniper = new Sniper<Int32>(() => ++counter) {
                Interval = TimeSpan.FromMilliseconds(10)
            };

            sniper.OnNotification += (id, value) => {
                received.Add(value);
                if (received.Count >= 3)
                    cts.Cancel();
            };
            sniper.OnCompleted         += (sender, ts, id, _) => completed = true;
            sniper.OnExceptionOccurred += (sender, ts, id, e) => hadError  = true;

            await sniper.StartToFireAsync(cts.Token);

            Assert.That(received,  Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(hadError,  Is.False);
            Assert.That(completed, Is.False);

        }

        [Test]
        public async Task StartToFireAsync_ZeroInterval_EmitsImmediately()
        {

            var received = new List<String>();

            using var sniper = new Sniper<String>(["a", "b", "c"]) {
                Interval = TimeSpan.Zero
            };

            sniper.OnNotification += (id, value) => received.Add(value);

            await sniper.StartToFireAsync();

            Assert.That(received, Is.EqualTo(new[] { "a", "b", "c" }));

        }

        [Test]
        public async Task StartToFireAsync_ExceptionInFunc_RaisesOnExceptionOccurred()
        {

            Exception? captured = null;

            using var sniper = new Sniper<Int32>(() => throw new InvalidOperationException("boom")) {
                Interval = TimeSpan.Zero
            };

            sniper.OnExceptionOccurred += (sender, ts, id, e) => captured = e;

            await sniper.StartToFireAsync();

            Assert.That(captured, Is.TypeOf<InvalidOperationException>());
            Assert.That(captured!.Message, Is.EqualTo("boom"));

        }

    }

}
