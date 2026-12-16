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

using System.Globalization;

using BenchmarkDotNet.Attributes;

using org.GraphDefined.Vanaheimr.Illias;

#endregion

using org.GraphDefined.Vanaheimr.MetrologicalCBOR;

namespace org.GraphDefined.Vanaheimr.Styx.Benchmarks
{

    [MemoryDiagnoser]
    public class MetrologyBenchmarks
    {

        private Watt[]  watts       = [];
        private Char[]  formatBuf   = new Char[64];

        [GlobalSetup]
        public void Setup()
        {
            watts = new Watt[1024];
            for (var i = 0; i < watts.Length; i++)
                watts[i] = Watt.FromW(1000m + i * 0.5m);
        }

        [Benchmark]
        public Watt Watt_Parse_String()
            => Watt.Parse("22.5 kW");

        [Benchmark]
        public Boolean Watt_TryParse_Span()
            => Watt.TryParse("22.5 kW".AsSpan(), CultureInfo.InvariantCulture, out _);

        [Benchmark]
        public Boolean Watt_TryFormat_Span()
            => watts[0].TryFormat(formatBuf, out _, default, CultureInfo.InvariantCulture);

        [Benchmark]
        public Watt Watt_Sum_1024()
            => watts.Sum();

        [Benchmark]
        public Watt Watt_Avg_1024()
            => watts.Avg();

        [Benchmark]
        public Boolean MetrologicalValue_TryParse()
            => MetrologicalValue.TryParse("1234.567e-3", out _);

    }

}
