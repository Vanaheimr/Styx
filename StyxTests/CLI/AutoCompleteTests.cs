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

using org.GraphDefined.Vanaheimr.CLI;

#endregion

namespace org.GraphDefined.Vanaheimr.Styx.Tests.CLI
{

    [TestFixture]
    public class AutoCompleteTests
    {

        private String tempDir = String.Empty;

        [SetUp]
        public void SetUp()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "styx-autocomplete-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(Path.Combine(tempDir, "alpha_one.txt"), "1");
            File.WriteAllText(Path.Combine(tempDir, "alpha_two.txt"), "2");
            File.WriteAllText(Path.Combine(tempDir, "README"),        "no extension");
            Directory.CreateDirectory(Path.Combine(tempDir, "sub_folder"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Test]
        public void SingleFileMatch_CompletesFullPathWithoutCrashing()
        {
            var result = AutoComplete.AutoCompletePath(Path.Combine(tempDir, "READ"));

            Assert.That(result.Candidates,   Has.Count.EqualTo(1));
            Assert.That(result.ExpandedPath, Is.EqualTo(Path.Combine(tempDir, "README")));
        }

        [Test]
        public void SingleDirectoryMatch_AppendsPlatformSeparator()
        {
            var result = AutoComplete.AutoCompletePath(Path.Combine(tempDir, "sub_"));

            Assert.That(result.Candidates,   Has.Count.EqualTo(1));
            Assert.That(result.ExpandedPath, Is.EqualTo(Path.Combine(tempDir, "sub_folder") + Path.DirectorySeparatorChar));
        }

        [Test]
        public void MultipleMatches_ExpandsLongestCommonPrefix()
        {
            var result = AutoComplete.AutoCompletePath(Path.Combine(tempDir, "al"));

            Assert.That(result.Candidates,   Has.Count.EqualTo(2));
            Assert.That(result.ExpandedPath, Is.EqualTo(Path.Combine(tempDir, "alpha_")));
        }

        [Test]
        public void ForwardSlashes_WorkOnAllPlatforms()
        {
            var forwardSlashInput = tempDir.Replace('\\', '/') + "/READ";
            var result            = AutoComplete.AutoCompletePath(forwardSlashInput);

            Assert.That(result.Candidates,   Has.Count.EqualTo(1));
            Assert.That(result.ExpandedPath, Is.EqualTo(Path.Combine(tempDir, "README")));
        }

        [Test]
        public void EmptyOrWhitespace_ReturnsUnchanged()
        {
            var result = AutoComplete.AutoCompletePath("   ");

            Assert.That(result.ExpandedPath, Is.EqualTo("   "));
            Assert.That(result.Candidates,   Is.Empty);
        }

    }

}
