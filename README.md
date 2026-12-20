![Styx logo](/artwork/styx_small.png)

[![CI](https://github.com/Vanaheimr/Styx/actions/workflows/ci.yml/badge.svg)](https://github.com/Vanaheimr/Styx/actions/workflows/ci.yml)

**Styx** is a .NET 11 foundation library by [GraphDefined](https://www.graphdefined.com) combining data-flow processing, core domain primitives, geospatial types, and an interactive CLI framework.

> **Standalone companion libraries:** RFC 8949 Deterministic CBOR, Metrological CBOR (Tag 44252), and strongly-typed SI units (`Watt`, `WattHour`, `Volt`, `Ampere`, `Meter`, `IMetrology<T>`, `StdDev<T>`, …) now live in [MetrologicalCBOR.NET](https://github.com/Vanaheimr/MetrologicalCBOR.NET) (`org.GraphDefined.Vanaheimr.MetrologicalCBOR`). RFC 9052 / 9338 / 8152 COSE signing, encryption, MACs, and X.509 support now live in [COSE.NET](https://github.com/Vanaheimr/COSE.NET) (`org.GraphDefined.Vanaheimr.COSE`).

### Modules

| Module | Namespace | Description |
|---|---|---|
| **Illias** | `org.GraphDefined.Vanaheimr.Illias` | Core primitives, lock-free `ConcurrentList<T>`, `ConcurrentLog<T>`, percentages (`Percentage`, `SignedPercentage`), I18N (`I18NString`, `Country`, `Languages`), geometry, timestamps, custom data, and JSON/XML extensions. |
| **Aegir** | `org.GraphDefined.Vanaheimr.Aegir` | Geospatial primitives (`GeoCoordinate`, `Latitude`, `Longitude`, `Altitude`, `GeoHash`, `GeoBoundingBox`, `GeoFence`) and GeoJSON support. |
| **CLI** | `org.GraphDefined.Vanaheimr.CLI` | Interactive command-line framework with `VT100Terminal` support, persistent command history, command quoting, and cross-platform path autocompletion. |
| **Pipes** | `org.GraphDefined.Vanaheimr.Styx` | Lazy pull-based data-flow pipelines (`IEndPipe<T>`, filter, transform, branch, and side-effect pipes). |
| **Arrows** | `org.GraphDefined.Vanaheimr.Styx.Arrows` | Push-based event-driven data-flow graphs (`IArrowSender<T>`, `IArrowReceiver<T>`, `Sniper<T>`, filter/action/buffer arrows). |

### Examples

#### Aegir (Geospatial)

```csharp
using org.GraphDefined.Vanaheimr.Aegir;

var jena   = GeoCoordinate.Create(Latitude.Parse(50.9271), Longitude.Parse(11.5892));
var berlin = GeoCoordinate.Create(Latitude.Parse(52.5200), Longitude.Parse(13.4050));
var km     = jena.DistanceKM(berlin);
```

#### Pipes & Arrows

```csharp
using org.GraphDefined.Vanaheimr.Styx;
using org.GraphDefined.Vanaheimr.Styx.Arrows;

// Pull-based Pipes
var filtered = new List<Int32> { 0, 1, 2, 2, 3, 4, 4, 5, 6, 7, 8, 9 }
    .DuplicateFilter()
    .RangeFilter(2, 7)
    .Skip(2)
    .ToList();

// Push-based Arrows (async with PeriodicTimer + CancellationToken)
using var sniper = new Sniper<Int32>([1, 2, 3]) { Interval = TimeSpan.FromMilliseconds(100) };
sniper.OnNotification += (eventTrackingId, value) => Console.WriteLine(value);
await sniper.StartToFireAsync(CancellationToken.None);
```

### Requirements & Building

- **.NET 11 SDK** (`net11.0`)
- **[MetrologicalCBOR.NET](https://github.com/Vanaheimr/MetrologicalCBOR.NET)
  beside this repository**: `Styx/Styx.csproj` finds it at
  `../MetrologicalCBOR.NET`, the way Hermod finds Styx. Another place is given
  with `-p:MetrologicalCBORProject=<path to MetrologicalCBOR.csproj>`.

```bash
git clone https://github.com/Vanaheimr/Styx.git
git clone https://github.com/Vanaheimr/MetrologicalCBOR.NET.git
cd Styx
```

```bash
# Build & run unit tests (Release enables TreatWarningsAsErrors)
dotnet test StyxTests/StyxTests.csproj --configuration Release

# Run benchmarks
dotnet run --configuration Release --project StyxBenchmarks/StyxBenchmarks.csproj -- --filter *ConcurrentList*
```

### Documentation & Specifications

- CBOR, Metrological CBOR (Tag 44252), and SI units: [MetrologicalCBOR.NET](https://github.com/Vanaheimr/MetrologicalCBOR.NET) (cross-verified via [MCBORConformanceTests](https://github.com/Vanaheimr/MCBORConformanceTests)).
- COSE and X.509: [COSE.NET](https://github.com/Vanaheimr/COSE.NET).

- The object identifiers under GraphDefined's Private Enterprise Number 60483 are recorded in the [OID registry](OID-Registry.md).
- Security reporting instructions are in [SECURITY.md](SECURITY.md).

### License & Contributions

Styx is released under the [Apache License 2.0](LICENSE). See [NOTICE](NOTICE) for third-party credits.
Issues and pull requests are welcome at [github.com/Vanaheimr/Styx](https://github.com/Vanaheimr/Styx/issues).
