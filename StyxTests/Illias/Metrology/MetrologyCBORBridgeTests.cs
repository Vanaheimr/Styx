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

using org.GraphDefined.Vanaheimr.Illias;
using org.GraphDefined.Vanaheimr.MetrologicalCBOR;

#endregion

namespace org.GraphDefined.Vanaheimr.Illias.Tests
{

    [TestFixture]
    public class MetrologyCBORBridgeTests
    {

        [Test]
        public void StdDev_bridges_into_the_measurement_uncertainty()
        {

            var stdDev  = new StdDev<Decimal>(5.00m, 0.02m);

            var value   = stdDev.AsMetrologicalValue(
                              UnitOfMeasure.Ampere,
                              SIPrefix.Milli
                          );

            Assert.That(value, Is.EqualTo(new MetrologicalValue(5.00m, UnitOfMeasure.Ampere, SIPrefix.Milli, 0.02m)));

        }

        [Test]
        public void Typed_metrology_structs_bridge_to_metrological_values()
        {

            // Watt...
            var power = Watt.FromW(1500m).AsMetrologicalValue(SIPrefix.Kilo);

            Assert.That(power.ToString(),                     Is.EqualTo("1.5 kW"));
            Assert.That(power.TryToWatt(out var watt),        Is.True);
            Assert.That(watt.Value,                           Is.EqualTo(1500m));

            // WattHour...
            var energy = WattHour.FromWh(42000m).AsMetrologicalValue(SIPrefix.Kilo);

            Assert.That(energy.ToString(),                    Is.EqualTo("42 kWh"));
            Assert.That(energy.TryToWattHour(out var wh),     Is.True);
            Assert.That(wh.Value,                             Is.EqualTo(42000m));

            // Kilogram bridges to (Gram, Kilo)...
            var mass = Kilogram.FromKG(5m).AsMetrologicalValue();

            Assert.That(mass.Unit,                            Is.EqualTo((UnitExpression) UnitOfMeasure.Gram));
            Assert.That(mass.Prefix,                          Is.EqualTo(SIPrefix.Kilo));
            Assert.That(mass.ToString(),                      Is.EqualTo("5 kg"));

            Assert.That(mass.TryToKilogram(out var kilogram), Is.True);
            Assert.That(kilogram.Value,                       Is.EqualTo(5m));

            // ...and 5000 g is 5 kg as well!
            Assert.That(new MetrologicalValue(5000m, UnitOfMeasure.Gram).TryToKilogram(out var kilogram2), Is.True);
            Assert.That(kilogram2.Value,                      Is.EqualTo(5m));

            // The wrong unit does not convert...
            Assert.That(power.TryToWattHour(out _),           Is.False);

        }

        [Test]
        public void Every_metrology_struct_bridges_to_a_metrological_value()
        {

            Assert.That(Farad.        FromF  (5).AsMetrologicalValue().Unit, Is.EqualTo((UnitExpression) UnitOfMeasure.Farad));
            Assert.That(Henry.        FromH  (5).AsMetrologicalValue().Unit, Is.EqualTo((UnitExpression) UnitOfMeasure.Henry));
            Assert.That(Siemens.      FromS  (5).AsMetrologicalValue().Unit, Is.EqualTo((UnitExpression) UnitOfMeasure.Siemens));
            Assert.That(BitPerSecond. FromBPS(5).AsMetrologicalValue().Unit, Is.EqualTo((UnitExpression) UnitOfMeasure.BitPerSecond));
            Assert.That(BytePerSecond.FromBPS(5).AsMetrologicalValue().Unit, Is.EqualTo((UnitExpression) UnitOfMeasure.BytePerSecond));

            Assert.That(Henry.FromMH(5).AsMetrologicalValue(SIPrefix.Milli).TryToHenry(out var henry),  Is.True);
            Assert.That(henry.Value,                                         Is.EqualTo(0.005m));

            Assert.That(Farad.FromPF(5).AsMetrologicalValue().TryToFarad(out var farad),                Is.True);
            Assert.That(farad.Value,                                         Is.EqualTo(0.000000000005m));

            Assert.That(BitPerSecond.FromMBPS(5).AsMetrologicalValue(SIPrefix.Mega).TryToBitPerSecond(out var bits), Is.True);
            Assert.That(bits.Value,                                          Is.EqualTo(5_000_000m));

            var resistance = new MetrologicalValue(50m, UnitOfMeasure.Ohm);
            Assert.That(resistance.TryToOhm(out var ohm),                    Is.True);
            Assert.That(ohm.Value,                                           Is.EqualTo(50m));
            Assert.That(ohm.AsMetrologicalValue().Unit,                      Is.EqualTo((UnitExpression) UnitOfMeasure.Ohm));

            Assert.That(new MetrologicalValue(5m, UnitOfMeasure.Watt).TryToFarad(out _), Is.False);

        }

    }

}
