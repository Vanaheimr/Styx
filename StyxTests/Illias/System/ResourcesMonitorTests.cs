/*
 * Copyright (c) 2010-2027 GraphDefined GmbH <achim.friedland@graphdefined.com>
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

using org.GraphDefined.Vanaheimr.Illias;

#endregion

namespace org.GraphDefined.Vanaheimr.Styx.Tests.Illias
{

    [TestFixture]
    public class ResourcesMonitorTests
    {

        [Test]
        public void MemoryMetrics_ZeroTotal_DoesNotProduceNaNOrInfinity()
        {

            var metrics1 = new MemoryMetrics(Total: 0, Used: 0, Free: 0);
            Assert.That(metrics1.FreePercentage, Is.EqualTo(0));
            Assert.That(metrics1.UsedPercentage, Is.EqualTo(0));

            var metrics2 = new MemoryMetrics(Total: 0, Free: 0);
            Assert.That(metrics2.FreePercentage, Is.EqualTo(0));
            Assert.That(metrics2.UsedPercentage, Is.EqualTo(0));

        }

        [Test]
        public void MemoryMetrics_ComputesPercentages()
        {

            var metrics = new MemoryMetrics(Total: 1000, Free: 250);
            Assert.That(metrics.Used,           Is.EqualTo(750));
            Assert.That(metrics.FreePercentage, Is.EqualTo(25).Within(0.001));
            Assert.That(metrics.UsedPercentage, Is.EqualTo(75).Within(0.001));

        }

        [Test]
        public async Task CheckResourcesAsync_InvalidDrivePath_DoesNotThrow()
        {

            using var monitor = new ResourcesMonitor(
                HighPrivateRAMUsageThreshold: UInt64.MaxValue,
                FreeSystemMemoryThreshold:    0,
                PathAndFreeSpaceThresholds:   [Tuple.Create("/nonexistent-drive-path-xyz-12345", 10.0)]
            );

            var currentRamReported = false;
            monitor.OnCurrentRAMUsage += (sender, timestamp, byOS, shared, priv, threshold) => {
                currentRamReported = true;
                return Task.CompletedTask;
            };

            await Assert.DoesNotThrowAsync(async () => await monitor.CheckResourcesAsync());
            Assert.That(currentRamReported, Is.True);

        }

        [Test]
        public async Task CheckResourcesAsync_HighPrivateRAMUsage_TriggersEvent()
        {

            using var monitor = new ResourcesMonitor(
                HighPrivateRAMUsageThreshold: 0,
                FreeSystemMemoryThreshold:    0,
                PathAndFreeSpaceThresholds:   []
            );

            var    highRamTriggered = false;
            UInt64 reportedPrivate  = 0;

            monitor.OnHighRAMUsage += (sender, timestamp, byOS, shared, priv, threshold) => {
                highRamTriggered = true;
                reportedPrivate  = priv;
                return Task.CompletedTask;
            };

            await monitor.CheckResourcesAsync();

            Assert.That(monitor.CurrentPrivateRAMUsage, Is.GreaterThan(0UL));
            Assert.That(highRamTriggered,               Is.True);
            Assert.That(reportedPrivate,                Is.EqualTo(monitor.CurrentPrivateRAMUsage));

        }

        /// <summary>
        /// Windows is asked itself how much memory there is, and how much of it is free.
        /// "wmic", which was asked before, is gone from newer versions of Windows: the
        /// answer there was an exception.
        /// </summary>
        [Test]
        public void GetMemoryMetricsOnWindows_AsksWindows()
        {

            var metrics = ResourcesMonitor.GetMemoryMetricsOnWindows();

            if (!OperatingSystem.IsWindows())
            {
                Assert.That(metrics,         Is.Null);
                return;
            }

            // What the garbage collector may use is all of it, or less where it is limited.
            var availableToGC = Math.Floor(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024.0 / 1024.0);

            Assert.That(metrics,             Is.Not.Null);
            Assert.That(metrics!.Total,      Is.GreaterThan(0).And.GreaterThanOrEqualTo(availableToGC));
            Assert.That(metrics.Free,        Is.GreaterThan(0).And.LessThan(metrics.Total));

        }

        /// <summary>
        /// A check on Windows knows the memory of the process, in MBytes as everything else,
        /// and that of the system, and warns when little of that is left. Without "wmic" the
        /// one was 0, and the warning never came.
        /// </summary>
        [Test]
        [Platform("Win")]
        public async Task CheckResourcesAsync_OnWindows_KnowsTheMemoryAndWarns()
        {

            using var monitor = new ResourcesMonitor(
                HighPrivateRAMUsageThreshold: UInt64.MaxValue,
                FreeSystemMemoryThreshold:    101,   // There is always less than that free.
                PathAndFreeSpaceThresholds:   []
            );

            MemoryMetrics? reported  = null;
            MemoryMetrics? warnedOf  = null;

            monitor.OnSystemMemory    += (sender, timestamp, metrics, threshold) => {
                reported = metrics;
                return Task.CompletedTask;
            };

            monitor.OnLowSystemMemory += (sender, timestamp, metrics, threshold) => {
                warnedOf = metrics;
                return Task.CompletedTask;
            };

            await monitor.CheckResourcesAsync();

            Assert.That(monitor.CurrentRAMUsageByOS,      Is.GreaterThan(0UL));
            Assert.That(monitor.CurrentRAMUsageByOS,      Is.EqualTo(monitor.CurrentSharedRAMUsage),  "both are the working set, in MBytes");

            Assert.That(monitor.FreeSystemMemoryMetrics,  Is.Not.Null);
            Assert.That(reported,                         Is.SameAs(monitor.FreeSystemMemoryMetrics));
            Assert.That(warnedOf,                         Is.SameAs(monitor.FreeSystemMemoryMetrics));

        }

    }

}
