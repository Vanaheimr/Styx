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

using BenchmarkDotNet.Attributes;

using org.GraphDefined.Vanaheimr.Illias;

#endregion

namespace org.GraphDefined.Vanaheimr.Styx.Benchmarks
{

    [MemoryDiagnoser]
    public class ConcurrentListBenchmarks
    {

        private ConcurrentList<Int32>  list = null!;

        [Params(16, 256)]
        public Int32 N { get; set; }

        [GlobalSetup]
        public void Setup()
            => list = new ConcurrentList<Int32>(Enumerable.Range(0, N));

        [Benchmark]
        public Int64 Iterate_LockFree()
        {
            Int64 sum = 0;
            foreach (var item in list)
                sum += item;
            return sum;
        }

        [Benchmark]
        public Int32 FirstAndLast()
            => list.First() + list.Last();

        [Benchmark]
        public Boolean Any_Match()
            => list.Any(x => x == N - 1);

        [Benchmark]
        public Int32 TryAddAndRemove()
        {
            list.TryAdd(9999);
            list.TryRemove(9999);
            return list.Count;
        }

    }

}
