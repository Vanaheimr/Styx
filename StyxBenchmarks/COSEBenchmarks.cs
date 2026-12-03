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

using Org.BouncyCastle.Security;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;

using org.GraphDefined.Vanaheimr.Illias;

#endregion

namespace org.GraphDefined.Vanaheimr.Styx.Benchmarks
{

    [MemoryDiagnoser]
    public class COSEBenchmarks
    {

        private Byte[]                  payload           = [];
        private ECPrivateKeyParameters  p256Private       = null!;
        private ECPublicKeyParameters   p256Public        = null!;
        private ECPrivateKeyParameters  brainpoolPrivate  = null!;
        private ECPublicKeyParameters   brainpoolPublic   = null!;
        private COSESign1               signedP256        = null!;
        private COSESign1               signedBrainpool   = null!;
        private Byte[]                  encodedP256       = [];

        [GlobalSetup]
        public void Setup()
        {

            payload = "Metrological measurement payload for COSE_Sign1 benchmark.".ToUTF8Bytes();

            (p256Private,      p256Public)      = GenerateKeyPair("P-256");
            (brainpoolPrivate, brainpoolPublic) = GenerateKeyPair("brainpoolP256r1");

            signedP256      = COSESign1.Sign(payload, p256Private,      COSEAlgorithm.ESP256);
            signedBrainpool = COSESign1.Sign(payload, brainpoolPrivate, COSEAlgorithm.ESB256);
            encodedP256     = signedP256.ToByteArray();

        }

        private static (ECPrivateKeyParameters Private, ECPublicKeyParameters Public) GenerateKeyPair(String Curve)
        {
            var domainParameters = COSECurve.Parse(Curve).DomainParameters!;
            var generator        = new ECKeyPairGenerator();
            generator.Init(new ECKeyGenerationParameters(domainParameters, new SecureRandom()));
            var keyPair          = generator.GenerateKeyPair();
            return ((ECPrivateKeyParameters) keyPair.Private, (ECPublicKeyParameters) keyPair.Public);
        }

        [Benchmark]
        public COSESign1 Sign_ESP256_P256()
            => COSESign1.Sign(payload, p256Private, COSEAlgorithm.ESP256);

        [Benchmark]
        public Boolean Verify_ESP256_P256_Platform()
            => signedP256.Verify(p256Public);

        [Benchmark]
        public COSESign1 Sign_ESB256_Brainpool()
            => COSESign1.Sign(payload, brainpoolPrivate, COSEAlgorithm.ESB256);

        [Benchmark]
        public Boolean Verify_ESB256_Brainpool_BouncyCastle()
            => signedBrainpool.Verify(brainpoolPublic);

        [Benchmark]
        public Boolean ParseAndVerify_ESP256_P256()
            => COSESign1.Parse(encodedP256).Verify(p256Public);

    }

}
