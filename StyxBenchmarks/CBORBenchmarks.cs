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
    public class CBORBenchmarks
    {

        private Byte[]     encodedMap = [];
        private CBORValue  document;

        [GlobalSetup]
        public void Setup()
        {

            var writer = new CBORWriter();
            writer.WriteStartMap(6);

            writer.WriteTextString("id");
            writer.WriteTextString("DE*GEF*E123456789*1");

            writer.WriteTextString("timestamp");
            writer.WriteUInt64(1764784958);

            writer.WriteTextString("power_w");
            writer.WriteDouble(22140.5);

            writer.WriteTextString("active");
            writer.WriteBoolean(true);

            writer.WriteTextString("samples");
            writer.WriteStartArray(16);
            for (var i = 0; i < 16; i++)
                writer.WriteInt64(i * 100 - 400);
            writer.WriteEndArray();

            writer.WriteTextString("payload");
            writer.WriteByteString(new Byte[64]);

            writer.WriteEndMap();

            encodedMap = writer.ToByteArray();
            document   = CBORValue.Parse(encodedMap);

        }

        [Benchmark(Baseline = true)]
        public Int64 CBORReader_ZeroCopyWalk()
        {

            var reader = new CBORReader(encodedMap);
            var count  = reader.ReadStartMap() ?? 0;
            Int64 sum  = 0;

            for (var i = 0; i < count; i++)
            {
                var key = reader.ReadTextString();
                switch (key)
                {
                    case "id":
                        sum += reader.ReadTextString().Length;
                        break;
                    case "timestamp":
                        sum += (Int64) reader.ReadUInt64();
                        break;
                    case "power_w":
                        sum += (Int64) reader.ReadDouble();
                        break;
                    case "active":
                        sum += reader.ReadBoolean() ? 1 : 0;
                        break;
                    case "samples":
                        var len = reader.ReadStartArray() ?? 0;
                        for (var j = 0; j < len; j++)
                            sum += reader.ReadInt64();
                        reader.ReadEndArray();
                        break;
                    case "payload":
                        sum += reader.ReadByteString().Length;
                        break;
                    default:
                        reader.SkipValue();
                        break;
                }
            }

            reader.ReadEndMap();
            return sum;

        }

        [Benchmark]
        public CBORValue CBORValue_Parse()
            => CBORValue.Parse(encodedMap);

        [Benchmark]
        public Byte[] CBORValue_ToByteArray()
            => document.ToByteArray();

        [Benchmark]
        public Byte[] CBORWriter_EncodeMap()
        {

            var writer = new CBORWriter();
            writer.WriteStartMap(6);

            writer.WriteTextString("id");
            writer.WriteTextString("DE*GEF*E123456789*1");

            writer.WriteTextString("timestamp");
            writer.WriteUInt64(1764784958);

            writer.WriteTextString("power_w");
            writer.WriteDouble(22140.5);

            writer.WriteTextString("active");
            writer.WriteBoolean(true);

            writer.WriteTextString("samples");
            writer.WriteStartArray(16);
            for (var i = 0; i < 16; i++)
                writer.WriteInt64(i * 100 - 400);
            writer.WriteEndArray();

            writer.WriteTextString("payload");
            writer.WriteByteString(new Byte[64]);

            writer.WriteEndMap();

            return writer.ToByteArray();

        }

    }

}
