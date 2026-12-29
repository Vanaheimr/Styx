# Working on Styx

Styx is the .NET foundation library of the Vanaheimr family: core primitives,
geospatial types, data-flow pipelines and an interactive CLI. It is a library
and almost never the thing being run — more than twenty repositories beside
this one build on it, so a change here is a change in all of them. Use English
for code, comments, documentation and commit messages; German with the
maintainer unless asked otherwise.

## Find the right file

The library is in `Styx/`, the tests in `StyxTests/`, the benchmarks in
`StyxBenchmarks/`. Five modules share one assembly and each keeps its own root
namespace, which is why `Styx/GlobalSuppressions.cs` waives IDE0130 for two of
them.

| Module | Namespace | Folder |
| --- | --- | --- |
| Illias | `org.GraphDefined.Vanaheimr.Illias` | `Styx/Illias/` |
| Aegir | `org.GraphDefined.Vanaheimr.Aegir` | `Styx/Aegir/` |
| CLI | `org.GraphDefined.Vanaheimr.CLI` | `Styx/CLI/` |
| Pipes | `org.GraphDefined.Vanaheimr.Styx` | `Styx/Styx/Pipes/` |
| Arrows | `org.GraphDefined.Vanaheimr.Styx.Arrows` | `Styx/Styx/Arrows/` |

Inside Illias, the areas that are touched most:

| Area | Files in `Styx/Illias/` |
| --- | --- |
| JSON parsing of domain objects | `ExtensionMethods/JSONExtentions.cs` (the `ParseMandatory`/`ParseOptional` family), `ExtensionMethods/JObjectExtentions.cs` |
| Canonical JSON | `JSON/CanonicalJSON.cs`, specified in `JSON/README.md` |
| Collections | `Collections/ConcurrentList.cs`, `Collections/ConcurrentLog.cs`, `Collections/HashedSet.cs` |
| Identifiers | `Ids/` (`IId`, `EventTracking_Id`, `System_Id`, …), `UUIDv7/UUIDv7.cs` |
| Internationalization | `I18N/I18NString.cs`, `I18N/Country.cs`, `I18N/Currency.cs`, `I18N/Languages.cs` |
| Time | `Time/` (`Timestamped<T>`, `ImmutableOpeningTimes`, `HourMin`, `Elapsed`) |
| Percentages | `Metrology/Percentage.cs` and its siblings |
| Custom data | `CustomData/`, `Helpers/AInternalData.cs` |

CBOR, Metrological CBOR (tag 44252) and the SI unit types such as `Watt` and
`IMetrology<T>` live in [MetrologicalCBOR.NET](https://github.com/Vanaheimr/MetrologicalCBOR.NET),
COSE signing, encryption and X.509 in [COSE.NET](https://github.com/Vanaheimr/COSE.NET).
They were moved out of this repository on purpose. Do not write a second one
here.

## Rules to keep

- **Every public member is somebody's API.** Hermod references this project as
  a sibling, about twenty repositories carry it as the submodule `libs/Styx`,
  and Norn, the WWCP repositories and Chargy build on those in turn. Removing
  or renaming a public member breaks a build you cannot see from here. Add the
  new member beside the old one and leave the old one deprecated.
- **`ParseOptional` says two things, in this order.** The return value is
  whether the property was there: `false` means absent (or JSON `null`), and
  `ErrorResponse` is then meaningless. `true` means present, and only then does
  `ErrorResponse` say whether it was valid. A present-but-invalid value must
  therefore return `true` **with** an error response — returning `false` drops
  it silently, which is exactly what hundreds of callers will do with it.
  `ParseMandatory` returns `false` with an error response for anything but a
  valid value.
- `TryParse` returns `false` and an error response. It does not throw for bad
  input. `Parse` throws `ArgumentException` for the same input.
- Parse and format with `CultureInfo.InvariantCulture` by default. Where a
  culture is honoured, as in `Percentage.Parse(Text, CultureInfo)`, it is an
  explicit parameter and never the ambient one. Three fixtures switch
  `CurrentCulture` to de-DE and back to catch what forgets this:
  `NumberTextCultureTests`, `PercentageTests` and `ISO8601_Tests`.
- `Nullable` is enabled and Release treats warnings as errors, so a nullable
  warning is a failed Release build, not a hint.
- `Directory.Build.props` imports the `Directory.Build.props` above it on
  purpose, and the file says why: without that line, a repository that carries
  Styx as a submodule silently loses its own build settings. Do not simplify
  it away. The same file stamps the commit it was built from into the assembly.
- The `Sensors` folders of both projects are excluded from compilation. Code
  changed there has no effect on anything.
- `MetrologicalCBOR.NET` is a sibling checkout, not a submodule. Nothing builds
  without it.

## Build and test

You need the .NET 11 SDK and MetrologicalCBOR.NET checked out beside this
repository.

```sh
git clone https://github.com/Vanaheimr/MetrologicalCBOR.NET.git ../MetrologicalCBOR.NET
dotnet build Styx.slnx --configuration Release
dotnet test StyxTests/StyxTests.csproj --configuration Release --no-build
```

- Release builds treat warnings as errors. Build Release before you hand over;
  Debug will not tell you.
- An incremental build re-reports nothing, so warnings you are hunting need
  `--no-incremental`.
- Run one test class with `--filter FullyQualifiedName~HistoryFileTests`.
- One test is skipped on Windows: `TheFileIsTheOwnersAlone` checks a POSIX file
  mode. That is the expected result there, not a gap.
- To build against another codec checkout, pass
  `-p:MetrologicalCBORProject=<absolute path to MetrologicalCBOR.csproj>`.
- Package versions are in `Directory.Packages.props`, not in the projects.
- Run benchmarks with
  `dotnet run --project StyxBenchmarks --configuration Release -- --filter "*ConcurrentList*"`.
- CI builds `Styx.slnx` and runs `StyxTests` on windows-latest and in a
  `debian:13` container, and neither leg cancels the other: red on exactly one
  platform is the signal worth having.

## Style

Follow `.editorconfig` and the code around you: framework type names (`String`,
`Int32`, `Boolean`), aligned columns, block-scoped namespaces, `#region` blocks
per member, XML documentation on public members and parameters in PascalCase.
New files start with the Apache 2.0 header of the existing ones. Tests are
NUnit with `Assert.That` and a `#region` per test, named as a sentence saying
what must hold.

## Prepare the change

- Add a test that fails without the change. For a new refusal, add a case that
  is still accepted.
- Run the full suite in Release. State which checks you ran and which you left
  out.
- For anything in `JSONExtentions.cs`, the identifier types or the collections,
  building Hermod is the cheapest way to find out what you broke.
- Commits are GPG-signed. Never bypass signing; if the key is locked, ask.
- Push to all three remotes, and check each one afterwards rather than the last
  command's output:
  1. `origin` — `git@github.com:Vanaheimr/Styx.git`
  2. `git1` — `ssh://git@git1.graphdefined.com:5001/Vanaheimr/Styx.git`
  3. `git2` — `ssh://git@git2.graphdefined.com:5002/Vanaheimr/Styx.git`
- Update the examples in [README.md](README.md) if they are affected, and
  `Styx/Illias/JSON/README.md` if the canonical encoding is.
- Vulnerabilities are reported privately. See [SECURITY.md](SECURITY.md).
