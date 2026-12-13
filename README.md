![Styx logo](/artwork/styx_small.png)

[![CI](https://github.com/Vanaheimr/Styx/actions/workflows/ci.yml/badge.svg)](https://github.com/Vanaheimr/Styx/actions/workflows/ci.yml)

**Styx** is a .NET 11 foundation library by [GraphDefined](https://www.graphdefined.com) combining data-flow processing, standards-compliant binary encoding and cryptography, SI metrology, geospatial primitives, and an interactive CLI framework.

### Modules

| Module | Namespace | Description |
|---|---|---|
| **CBOR** | `org.GraphDefined.Vanaheimr.Illias` | RFC 8949 CBOR zero-copy `ref struct` reader (`CBORReader`), writer (`CBORWriter`), document model (`CBORValue`), deterministic encoding, and JSON/diagnostic notation conversion. |
| **COSE** | `org.GraphDefined.Vanaheimr.Illias` | RFC 9052 / 9338 / 8152 COSE signing (`COSESign1`, `COSESign`, countersignatures), encryption (`COSEEncrypt0`, `COSEEncrypt`, ECDH-ES, ChaCha20/Poly1305), MACs (`COSEMac0`), X.509 chains, and `COSEKey`. |
| **Metrology** | `org.GraphDefined.Vanaheimr.Illias` | Strongly-typed SI units (`Watt`, `WattHour`, `Volt`, `Ampere`, `Ohm`, `Hertz`, `Meter`, …) implementing `IMetrology<T>` (generic math, `ISpanParsable<T>`, `ISpanFormattable`) plus `MetrologicalValue` and uncertainty helpers. |
| **Illias** | `org.GraphDefined.Vanaheimr.Illias` | Core primitives, lock-free `ConcurrentList<T>`, `ConcurrentLog<T>`, I18N (`I18NString`, `Country`, `Languages`), geometry, timestamps, custom data, and JSON/XML extensions. |
| **Aegir** | `org.GraphDefined.Vanaheimr.Aegir` | Geospatial primitives (`GeoCoordinate`, `Latitude`, `Longitude`, `Altitude`, `GeoHash`, `GeoBoundingBox`, `GeoFence`) and GeoJSON support. |
| **CLI** | `org.GraphDefined.Vanaheimr.CLI` | Interactive command-line framework with `VT100Terminal` support, persistent command history, command quoting, and cross-platform path autocompletion. |
| **Pipes** | `org.GraphDefined.Vanaheimr.Styx` | Lazy pull-based data-flow pipelines (`IEndPipe<T>`, filter, transform, branch, and side-effect pipes). |
| **Arrows** | `org.GraphDefined.Vanaheimr.Styx.Arrows` | Push-based event-driven data-flow graphs (`IArrowSender<T>`, `IArrowReceiver<T>`, `Sniper<T>`, filter/action/buffer arrows). |

### Examples

#### CBOR (RFC 8949)

```csharp
using org.GraphDefined.Vanaheimr.Illias;

var writer = new CBORWriter();
writer.WriteStartMap(2);
writer.WriteTextString("evse");
writer.WriteTextString("DE*GEF*E123456789*1");
writer.WriteTextString("power_w");
writer.WriteDouble(22000.0);
writer.WriteEndMap();

var bytes  = writer.ToByteArray();
var reader = new CBORReader(bytes);
var count  = reader.ReadStartMap(); // 2
```

#### COSE (RFC 9052)

```csharp
using org.GraphDefined.Vanaheimr.Illias;

var payload = "Meter reading".ToUTF8Bytes();
var signed  = COSESign1.Sign(payload, privateKey, COSEAlgorithm.ESP256);
var wire    = signed.ToByteArray();

var valid   = COSESign1.Parse(wire).Verify(publicKey);
```

#### Metrology

```csharp
using org.GraphDefined.Vanaheimr.Illias;

var power = Watt.Parse("22.5 kW");
var half  = power / 2m;
var total = new[] { Watt.FromkW(11), Watt.FromkW(22) }.Sum();
```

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

```bash
# Build & run unit tests (Release enables TreatWarningsAsErrors)
dotnet test StyxTests/StyxTests.csproj --configuration Release

# Run benchmarks
dotnet run --configuration Release --project StyxBenchmarks/StyxBenchmarks.csproj -- --filter *CBOR*
```

### Documentation & Specifications

- The [Metrological CBOR specification](https://github.com/OpenChargingTechnology/Whitepapers/tree/master/MetrologicalCBOR) defines tag 44252.
  The [conformance suite](https://github.com/Vanaheimr/MCBORConformanceTests) compares Styx with [MetrologicalCBOR.TS](https://github.com/Vanaheimr/MetrologicalCBOR.TS)
  and [MetrologicalCBOR.PY](https://github.com/Vanaheimr/MetrologicalCBOR.PY) for measurements and JSON, and with [COSE.TS](https://github.com/Vanaheimr/COSE.TS) for COSE and X.509.

- The object identifiers under GraphDefined's Private Enterprise Number 60483 are recorded in the [OID registry](OID-Registry.md).
- Security reporting instructions are in [SECURITY.md](SECURITY.md).

### License & Contributions

Styx is released under the [Apache License 2.0](LICENSE). See [NOTICE](NOTICE) for third-party credits.
Issues and pull requests are welcome at [github.com/Vanaheimr/Styx](https://github.com/Vanaheimr/Styx/issues).
