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

using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

namespace org.GraphDefined.Vanaheimr.Styx.Benchmarks
{

    public static class Program
    {

        public static void Main(String[] args)
        {

            // BenchmarkDotNet 0.15.x does not yet recognize net11.0 in its out-of-process
            // CsProjCoreToolchain (RuntimeMoniker.NotRecognized). InProcessEmitToolchain runs
            // directly on the active .NET 11 runtime with full MemoryDiagnoser support.
            var config = DefaultConfig.Instance
                .AddJob(Job.ShortRun.WithToolchain(InProcessEmitToolchain.Instance));

            BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);

        }

    }

}
