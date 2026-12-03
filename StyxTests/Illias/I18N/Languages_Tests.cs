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

#endregion

namespace org.GraphDefined.Vanaheimr.Styx.Tests.Illias.I18N
{

    [TestFixture]
    public class Languages_Tests
    {

        [Test]
        public void CountryToLanguages_MapsAustriaAndAustraliaCorrectly()
        {
            Assert.That(Country.Austria.ToLanguages(),    Is.EqualTo(Languages.de));
            Assert.That(Country.Austria.ToLanguages3(),   Is.EqualTo(Languages3.deu));
            Assert.That(Country.Australia.ToLanguages(),  Is.EqualTo(Languages.en));
            Assert.That(Country.Australia.ToLanguages3(), Is.EqualTo(Languages3.eng));
        }

        [Test]
        public void CountryToLanguages_MapsSwedenToSwedish()
        {
            Assert.That(Country.Sweden.ToLanguages(),  Is.EqualTo(Languages.sv));
            Assert.That(Country.Sweden.ToLanguages3(), Is.EqualTo(Languages3.swe));
        }

        [Test]
        public void CountryToLanguages_MapsCommonEuropeanAndEnglishCountries()
        {
            Assert.That(Country.Germany.ToLanguages(),       Is.EqualTo(Languages.de));
            Assert.That(Country.Germany.ToLanguages3(),      Is.EqualTo(Languages3.deu));
            Assert.That(Country.France.ToLanguages(),        Is.EqualTo(Languages.fr));
            Assert.That(Country.France.ToLanguages3(),       Is.EqualTo(Languages3.fra));
            Assert.That(Country.Italy.ToLanguages(),         Is.EqualTo(Languages.it));
            Assert.That(Country.Italy.ToLanguages3(),        Is.EqualTo(Languages3.ita));
            Assert.That(Country.Denmark.ToLanguages(),       Is.EqualTo(Languages.da));
            Assert.That(Country.Denmark.ToLanguages3(),      Is.EqualTo(Languages3.dan));
            Assert.That(Country.Norway.ToLanguages(),        Is.EqualTo(Languages.no));
            Assert.That(Country.Norway.ToLanguages3(),       Is.EqualTo(Languages3.nor));
            Assert.That(Country.Finland.ToLanguages(),       Is.EqualTo(Languages.fi));
            Assert.That(Country.Finland.ToLanguages3(),      Is.EqualTo(Languages3.fin));
            Assert.That(Country.UnitedStatesOfAmerica.ToLanguages(),  Is.EqualTo(Languages.en));
            Assert.That(Country.UnitedStatesOfAmerica.ToLanguages3(), Is.EqualTo(Languages3.eng));
        }

        [Test]
        public void LanguagesToLanguages3_MapsCommonLanguages()
        {
            Assert.That(Languages.de.ToLanguages3(), Is.EqualTo(Languages3.deu));
            Assert.That(Languages.en.ToLanguages3(), Is.EqualTo(Languages3.eng));
            Assert.That(Languages.fr.ToLanguages3(), Is.EqualTo(Languages3.fra));
            Assert.That(Languages.sv.ToLanguages3(), Is.EqualTo(Languages3.swe));
            Assert.That(Languages.es.ToLanguages3(), Is.EqualTo(Languages3.spa));
            Assert.That(Languages.nl.ToLanguages3(), Is.EqualTo(Languages3.nld));
        }

    }

}
