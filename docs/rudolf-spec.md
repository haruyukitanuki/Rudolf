# Specifications for Rudolf v2.0

**English** | [日本語](./rudolf-spec.ja.md)

## 1. Nomenclature

| Term      | Meaning                                                                                                       |
| --------- | ------------------------------------------------------------------------------------------------------------- |
| Sim       | A train simulator (BVE, TRAIN CREW, etc.) that emits Rudolf documents.                                        |
| Adapter   | Code that reads a sim's native API and translates to Rudolf on the wire.                                      |
| Consumer  | Anything that reads Rudolf documents: HMI display, drive recorder, web dashboard, physical device controller. |
| Producer  | Anything that emits Rudolf documents: typically the adapter inside or alongside a sim.                        |
| Section   | A top-level key of an `OutputDataFrame` (e.g., `physics`, `signals`).                                         |
| Extension | A namespaced sim- or vendor-specific block under `extensions:` (e.g., `bve:beaconRing`).                      |
| Scenario  | One running play-session of a sim, from scenario load to scenario end.                                        |
| HMI       | Human Machine Interface, i.e. 列車情報管理装置 (TIMS/INTEROS).                                                |
| Bogie     | A wheel truck (台車) under a car. A car has one or more bogies. Non-bogie fixed-axle groups are modeled as bogies (they draw identically). A Jacobs bogie is shared with the adjacent car and is listed only by the car on the bogie's left. |
| Axle      | A wheelset (車軸) belonging to a bogie. An axle has two wheels; Rudolf models the axle, never individual wheels. Each axle is either powered or unpowered (`isPowered`). |

## 2. Types of Documents

Rudolf defines three document types. All are JSON, UTF-8 encoded, camelCase.

| Document           | Direction      | Cadence                                      | Purpose                                        |
| ------------------ | -------------- | -------------------------------------------- | ---------------------------------------------- |
| `SimulatorProfile` | sim → consumer | Once per scenario load                       | Static metadata, capabilities, vocabulary maps |
| `OutputDataFrame`  | sim → consumer | Per-frame (typically 10 Hz/100 ms)           | Live train + game state snapshot               |
| `InputCommand`     | consumer → sim | Per input event                              | Device commands (notch, button, etc.)          |

Every document carries:

- `schemaVersion: string`: Rudolf spec version. Current version: `"2.0"`.
- `kind: 'SimulatorProfile' | 'OutputDataFrame' | 'InputCommand'`: discriminator.
- `scenarioId: string`: opaque identifier tying all documents of one play-session together. The same `scenarioId` appears on the SimulatorProfile, all OutputDataFrames in that scenario, and all InputCommands targeting it. This value can be in any format so long as it is unique to the current scenario session loaded in the game.
- `sentAt: string`: ISO 8601 timestamp at producer. Time zone designator MUST be defined.

## 3. Architecture

### 3.1 Envelope conventions

#### Style conventions

**Naming:** camelCase on the wire for property names and dictionary keys. C# producers convert from PascalCase via `System.Text.Json` operations (refer to [this guide](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/customize-properties)). TypeScript/JavaScript consumers read camelCase directly.

**Structure:** Choose appropriate JSON ignore and inclusion conditions such that items unsupported in this spec are not accidentally passed on the wire.

**Whitespace:** Amount of whitespace (e.g., for indenting) is not specified.

#### String encoding

All string values are emitted as literal UTF-8, with **no `\uXXXX` escape sequences**. Japanese text (station names, route names, vehicle names) MUST appear as-is on the wire (e.g. `"立会川"`, not `"\u7ACB\u4F1A\u5DDD"`). Producers configure their serializer's encoder accordingly (e.g. .NET `JavaScriptEncoder.UnsafeRelaxedJsonEscaping`); the documents are never embedded raw in HTML, so HTML-escaping the output is unnecessary. Consumers MUST accept both forms regardless (`\u`-escaped JSON decodes to the same string).

#### Units

- speed: **km/h**
- pressure: **kPa**
- distance/location: **meters**
- gradient: **‰** (permille)
- current: **A** (amperes)
- time: ISO 8601 strings

**Proportional units:** If the field has the unit of **%** (percent) or **‰** (permille), it means that the value is a proportion that is multiplied by 100 or 1000 respectively when communicated. For example,
- `physics.gradient` has the unit **‰**. If the gradient is -33‰, the field will have the value of `-33.0`.
- `cars.list[...].occupancyRate` has the unit **%**. If the occupancy is 150%, the field will have the value of `150.0`.

**Date and time:** Defined in ISO 8601 format. The implementation depends on the use case.
- General format specifications
  - Only the years 0000 through 9999 (inclusive) are allowed.
- Header `sentAt`
  - MUST *include* the time zone designator. This allows synchronization of documents emitted in different time zones.
- Scenario times (e.g., `OutputDataFrame.time.sim` and `OutputDataFrame.stations.*`):
  - MUST *exclude* the time zone designator, thereby representing local time in the simulator.
  - The capability `time.dateKnown` tells the consumer if a reasonable date for the scenario can be guaranteed.
  - The date MUST increment past midnight in simulator time.

#### Raw Values

Producers SHOULD emit raw values that preserve all physical information from the sim. Data fidelity MUST be preserved; values MUST NOT be transformed, clamped, or otherwise modified in a way that loses detail. The sim's physical gauge limitations (e.g., a needle that only moves in one direction) are a display concern for the consumer, not a reason to distort the data layer.

As an illustration, `cars.list[].bogies[].amperage` may represent regenerative or dynamic braking current, which is physically negative. Some sims emit this as a positive value because the cab's ammeter gauge only points one way and the driver discerns the sign by context. In Rudolf, if the physical current is negative, the field MUST be negative. Producers MUST NOT emit `Math.Abs(amperage)` just because the gauge can only show positives. Consumers that drive a physical gauge or HMI are responsible for mapping negative values to their display range.

Similarly, producers MUST NOT clamp values to a "reasonable" range, round, smooth, or interpolate unless the sim itself does so natively, or unless it is strictly necessary for data-type safety.

Wire stability exception: Non-finite numbers (e.g., `NaN`, `+Infinity`) MUST be converted to `0`. This is because such values are not supported in the JSON specification.

#### Nullables

A field set to `null` means that "the sim really doesn't have this value right now."

A field that's absent from the JSON MEANS "the sim doesn't support this field at all" (also signaled in SimulatorProfile.capabilities). Producers SHOULD prefer `null` over absent for fields they generally produce but currently lack.

#### Enum Behavior

There are many fields that allow a small subset of string values (e.g., mascon brake type) or integer values (e.g., reverser position). These are likely to be implemented as `enum` or an equivalent type. However, the behavior of such types varies with programming languages and project settings.

Producers MUST match the specified primitive type (string or integer) when writing such values. Similarly, consumers MUST reject values of an incorrect type.

#### Versioning

All documents carry a single `schemaVersion` at the envelope level. A breaking change to any section bumps `schemaVersion`. Consumers MUST tolerate unknown fields added in future minor versions (read what they know, ignore what they don't).

### 3.2 Document structure

```
SimulatorProfile = { schemaVersion, kind, scenarioId, sentAt, sequence, sim, scenario, vehicle, capabilities, vocabularies }

OutputDataFrame = { schemaVersion, kind, scenarioId, sentAt,
                time, diagram, stations, physics, controllers, doors,
                lamps, ats, signals, speedLimits, cars, switches, gameState,
                extensions? }

InputCommand = { schemaVersion, kind, scenarioId, sentAt, sequenceNumber, command }
```

### 3.3 Extensibility

- **Extension blocks:** `extensions.<sim>:<concern>` namespacing. Examples: `bve:beaconRing`, `bve:atsPanelArray`. Third parties can author their own blocks freely.
- **Vocabularies:** Default vocabularies (signal phases, signal-phase speeds, lamp keys, transponder type meanings) are published in this spec. `SimulatorProfile.vocabularies` MAY override per-scenario.

## 4. SimulatorProfile

Sent once on scenario load. Re-sent on vehicle change. Cacheable by `scenarioId` and `sequence`.

- `scenarioId` is only changed when a new drive is started.
- `sequence` (type `long`) is incremented when data changes mid-drive (e.g. coupling/uncoupling, service type changes, signal-aspect speeds for a different track section).

```json
{
  "schemaVersion": "2.0",
  "kind": "SimulatorProfile",
  "scenarioId": "51a35aec-d930-455f-a8fa-58f686f87254",
  "sentAt": "2026-07-02T20:18:18.3444612+00:00",
  "sequence": 1,
  "sim": {
    "name": "TRAIN CREW",
    "version": null,
    "adapterName": "Tanuden.Rudolf.Adapters.TrainCrew",
    "adapterVersion": "0.1.0"
  },
  "scenario": {
    "title": "777",
    "route": "",
    "author": null,
    "scenarioStartTime": "2026-09-06T07:42:00",
    "diagramNumber": "777",
    "boundFor": "館浜",
    "serviceType": "普通"
  },
  "vehicle": {
    "name": "4300",
    "model": "",
    "operator": "",
    "cars": [
      {
        "carNo": 1,
        "model": "4300",
        "hasDriverCab": true,
        "hasConductorCab": true,
        "hasMotor": true,
        "hasPantograph": false,
        "cabDirection": "Right",
        "pantographType": null,
        "pantographDirection": null,
        "length": 20,
        "unladenMass": -1
      },
      {
        "carNo": 2,
        "model": "4300",
        "hasDriverCab": false,
        "hasConductorCab": false,
        "hasMotor": false,
        "hasPantograph": true,
        "cabDirection": null,
        "pantographType": null,
        "pantographDirection": null,
        "length": 20,
        "unladenMass": -1
      },
      {
        "carNo": 3,
        "model": "4300",
        "hasDriverCab": false,
        "hasConductorCab": false,
        "hasMotor": false,
        "hasPantograph": false,
        "cabDirection": null,
        "pantographType": null,
        "pantographDirection": null,
        "length": 20,
        "unladenMass": -1
      },
      {
        "carNo": 4,
        "model": "4300",
        "hasDriverCab": true,
        "hasConductorCab": true,
        "hasMotor": true,
        "hasPantograph": false,
        "cabDirection": "Left",
        "pantographType": null,
        "pantographDirection": null,
        "length": 20,
        "unladenMass": -1
      }
    ],
    "leadCar": 4,
    "totalLength": 80,
    "totalUnladenMass": -1,
    "capabilities": {
      "masconType": "OneHandle",
      "masconBrakeType": "Notched",
      "powerNotches": 5,
      "pHoldingBrakeNotches": 0,
      "brakeNotches": 7,
      "bHoldingBrakeNotches": 0,
      "ebNotch": 8,
      "cpStartPressure": 750,
      "cpStopPressure": 880,
      "cpGaugeMinPressure": 0,
      "cpGaugeMaxPressure": 1000,
      "sapEbPressure": 410,
      "sapMaxServicePressure": 400
    }
  },
  "capabilities": {
    "time.dateKnown": false,
    "physics.gradient": true,
    "physics.curveRadius": false,
    "physics.length": "All",
    "physics.mass": "None",
    "physics.erPressure": false,
    "physics.perCar": "All",
    "ats.richState": true,
    "stations.next": "MultiStatic",
    "speedLimits.next": "Single",
    "signals.next": "Single",
    "cars.bpPressure": false,
    "cars.sapPressure": false,
    "cars.auxPressure": false,
    "cars.faults": true,
    "cars.bogies": true,
    "input.command.SetNotch": true,
    "input.command.SetPowerNotch": true,
    "input.command.SetBrakeNotch": true,
    "input.command.SetBrakeSAP": true,
    "input.command.SetReverser": true,
    "input.command.SetButton": true,
    "input.command.SetWiper": true,
    "input.command.SetAtoNotch": true,
    "input.command.SetDeadman": true
  },
  "vocabularies": {
    "lamps": null,
    "signalPhase": null,
    "transponders": null,
    "signalPhaseSpeed": null
  }
}
```

### 4.1 `sim`

- `name`: Simulator name.
- `version`: Simulator version, null if unknown.
- `adapterName`: Adapter name.
- `adapterVersion`: Adapter version.

### 4.2 `scenario`

- `title`: Scenario title.
- `route`: Route identity (e.g. file path stem or route-pack name).
- `author`: Scenario author if the simulator exposes it, null otherwise.
- `scenarioStartTime`: Scenario start time as ISO local datetime.
- `diagramNumber`: Train/diagram number when known at scenario load. Mirrors `OutputDataFrame.diagram.trainNumber`. Typically a short alphanumeric code, sometimes with kanji or kana (e.g. `"1234A"`, `"回567"`).
- `boundFor`: Destination when known at scenario load. Mirrors `OutputDataFrame.diagram.boundFor`. Not necessarily the final stop in the scenario.
- `serviceType`: Service type when known at scenario load. Mirrors `OutputDataFrame.diagram.serviceType`.

### 4.3 `vehicle`

#### 4.3.1 Naming

- `name`: human display name for the model (e.g. `"225系0番台"`). Ensure the correct kanji is used for kei (系) and bandai (番台). When the formation mixes more than one model, delimit them with a `+` (e.g. `"E231系1000番台+E233系3000番台"`).
- `model`: vehicle model identifier (e.g. `"225-0"`). For maximum interoperability it SHOULD be in `series-subseries` format; producers SHOULD romanise all kana in TitleCase. When the formation mixes more than one model, delimit them with a `+` (e.g. `"E231-1000+E233-3000"`).
- `operator`: operating company (e.g. `"EastJapanRailwayCompany"`, `"TokyuCorporation"`). To maximize compatibility, producers SHOULD refer to Japanese Wikipedia for the full official operator name (not group) and TitleCase it.

#### 4.3.2 Train Static Information

`leadCar` specifies which car is the front car in the scenario. This is not necessarily the car with the smallest number, nor the leftmost car on the display.

`totalLength` and `totalUnladenMass` specifies total quantities, or -1 if unknown. Note that:

- Total values are equal to the sum of per-car values ONLY when the respective `physics.length` or `physics.mass` capability is `All`.
- Freight mass MAY be included here if it cannot be excluded from car mass, but MUST be excluded from the load mass if done so.

#### 4.3.3 Per-car Static Information

`cars` specifies per-car details. Each entry corresponds to a single car. The cars are arranged from left to right in display order.

| Key in `cars` | Value | Description |
| :--- | :--- | :--- |
| `carNo` | `int` | Specifies the generation order of `OutputDataFrame.cars.list[...].carNo` |
| `model` | `string` | Per-car model code (e.g. `"KuHaE233"`, `"MoHa225-51xx"`) |
| `hasDriverCab` | `bool` or `null` | |
| `hasConductorCab` | `bool` or `null` | |
| `hasMotor` | `bool` or `null` | |
| `hasPantograph` | `bool` or `null` | |
| `cabDirection` | `Left`, `Right`, or `null` | Direction on HMI screen. |
| `pantographType` | `SingleArm`, `Scissor`, or `null` | Style of pantograph. |
| `pantographDirection` | `Left`, `Right`, `Both`, or `null` | Direction of pantograph on HMI screen. |
| `length` | `double` | Length in meters, or -1 if unknown. |
| `unladenMass` | `double` | Mass without passengers in kg, or -1 if unknown. Freight mass MAY be included here if it cannot be excluded from car mass, but MUST be excluded from the load mass if done so. |
| `bogies` | `BogieStatic[]` | Bogies under this car, left-to-right display order. Empty when composition is not provided. See below. |

`bogies` entries:

| Key | Value | Description |
| :--- | :--- | :--- |
| `position` | One of {`Left`, `Middle`, `Right`, `Jacobs`}. | Where the bogie sits under the car, in left-to-right display order. Positions need not be unique (a 4-bogie car lists `Left`, `Middle`, `Middle`, `Right`). Non-bogie fixed-axle groups use the same values (they draw identically). |
| `axles` | `AxleStatic[]` | Axles in this bogie, left-to-right. Array length is the axle count (2 typical, 3 for Co arrangement). |

`axles` entries:

| Key | Value | Description |
| :--- | :--- | :--- |
| `isPowered` | `bool` | True when this axle is powered (driven by a traction motor). Per-axle granularity covers the 0.5M and 0.75M configurations where only some axles of a bogie are powered. Motors are mounted on bogies; the powered/unpowered distinction belongs to the axle. |

A `Jacobs` bogie is shared between adjacent cars. It MUST be listed ONLY in the `bogies` of its owner: the car on the bogie's LEFT. The right-hand adjacent car MUST NOT list it. Consumers aggregating axle counts across cars therefore read each `Jacobs` entry exactly once; no deduplication is required.

#### 4.3.4 Vehicle Control Capabilities (`vehicle.capabilities`)

Static control-hardware description for the vehicle, distinct from the top-level `capabilities` map (which declares which live `OutputDataFrame` fields the adapter populates). Every field is nullable; `null` means the sim has no value for it right now.

- `masconType`: master-controller handle layout: `'OneHandle' | 'TwoHandle' | null` (MasconType).
- `masconBrakeType`: brake-handle behaviour: `'Notched' | 'LapCapable' | 'Continuous' | null` (MasconBrakeType). `LapCapable` is controls with lap (so it automatically implies continuous); `Continuous` is a non-notched handle with no lap position (e.g. direct/straight-air controls).
- `powerNotches`: number of power notches (e.g. P1..P5 = 5). `0` indicates an unnotched power handle; `null` means unknown.
- `pHoldingBrakeNotches`: number of holding-brake (抑速) positions in the negative power-handle range (`powerNotch = -1..-pHoldingBrakeNotches`), before N and power application. `0` indicates none; `null` means unknown. When `powerNotches = 0`, negative power positions coexist with `0..100` percentages.
- `brakeNotches`: number of service brake notches only; does not include `ebNotch`. For example, if a train has B1..B7, `brakeNotches = 7` and the EB notch that follows is `ebNotch = 8`. `0` indicates an unnotched brake handle; `null` means unknown.
- `bHoldingBrakeNotches`: number of holding-brake (抑速) positions in the negative brake-handle range, after N and just before brake application. `0` indicates none; `null` means unknown. The count is usually `0` or `1`, though any nonnegative count is valid.
- `ebNotch`: positive integer representing the raw brake notch threshold for EB (Emergency). `brakeNotches` refers to service brakes only and does not include `ebNotch` (e.g. for B1..B7, `brakeNotches = 7` and `ebNotch = 8`). For unnotched brake handles (`brakeNotches = 0`), raw values are percentages `0..100` and EB is declared as `ebNotch = 101`, one after `100`. For raw brake values (`controllers.brakeNotch` and `SetBrakeNotch`), any raw value `>= ebNotch` represents EB regardless of train type, and producers MUST preserve the raw value. When `ebNotch` is `null`, no per-vehicle EB threshold is defined.
- `cpStartPressure` / `cpStopPressure`: air compressor cut-in and cut-out pressures, in kPa. `-1` indicates the train does not use an automatic compressor; `null` means unknown.
- `cpGaugeMinPressure` / `cpGaugeMaxPressure`: minimum and maximum CP gauge pressures, in kPa, for rendering the CP gauge on an HMI. Each is `null` when unknown.
- `sapEbPressure` / `sapMaxServicePressure`: SAP emergency brake pressure and maximum SAP service brake pressure, in kPa. `0` is always the minimum; no fixed pressure values are prescribed (`410` is illustrative only). `null` means unknown.

`pHoldingBrakeNotches`, `bHoldingBrakeNotches`, and negative `powerNotch` and `brakeNotch` values are reserved for holding-brake notch selection because HMIs use them to display the selected notch. They MUST NOT be repurposed for any other meaning.

### 4.4 `capabilities`

This section provides information on how certain data fields are populated in the `OutputDataFrame`, or if the fields are used at all. It also specifies what types of `InputCommand` are supported by the sim. All keys are OPTIONAL; an undefined key MUST be treated as unsupported.

#### 4.4.1 OutputDataFrame Capabilities

| Key | Value | Description |
| :--- | :--- | :--- |
| `time.dateKnown` | `bool` | `true` if the simulator/producer can produce a real date. For example, a HMI may use this to determine if it should show the date. |
| `physics.gradient` | `bool` | |
| `physics.curveRadius` | `bool` | |
| `physics.erPressure` | `bool` | Availability of equalizing reservoir pressure. |
| `physics.length` | One of {`All`, `TotalOnly`, `None`}. | Length detail level in `SimulatorProfile.vehicle.cars`, `OutputDataFrame.physics`, and `OutputDataFrame.cars`. |
| `physics.mass` | One of {`All`, `TotalOnly`, `None`}. | Mass detail level in `SimulatorProfile.vehicle.cars`, `OutputDataFrame.physics`, and `OutputDataFrame.cars`. |
| `physics.perCar` | One of {`All`, `FirstCarOnly`, `None`}. | Per-car physics availability in `OutputDataFrame.cars`. `FirstCarOnly` means that data MUST be broadcast from the first index of the arrays. |
| `ats.richState` | `bool` | Availability of the `OutputDataFrame.ats.richState` collection (see §5.8). |
| `stations.next` | `NextItemArrayType` | |
| `speedLimits.next` | `NextItemArrayType` | |
| `signals.next` | `NextItemArrayType` | |
| `cars.bpPressure` | `bool` | Whether the simulator/producer can provide BP (brake pipe, ブレーキ管) pressure, and BP is present on at least one car. |
| `cars.sapPressure` | `bool` | Whether the simulator/producer can provide SAP (straight air pipe, 直通管) pressure, and SAP is present on at least one car. |
| `cars.auxPressure` | `bool` | Whether the simulator/producer can provide auxiliary reservoir pressure, and an auxiliary reservoir is present on at least one car. |
| `cars.faults` | `bool` | Availability of per-car fault reporting in `OutputDataFrame.cars.list[...].faults` (see §5.11). |
| `cars.bogies` | `bool` | Availability of per-bogie data in `OutputDataFrame.cars.list[...].bogies` (see §5.11). |

`NextItemArrayType` specifies the behavior of arrays that store objects in a scenario:

| Value | Length of array | Data in array |
| :--- | :--- | :--- |
| `None` | 0 item(s) | Nothing. |
| `Single` | 0 or 1 item(s) | The next object ahead of the train, or nothing. |
| `MultiDynamic` | Any number of items | Any number of objects ahead of the train, or nothing. Not necessarily to the end of the scenario. |
| `MultiStatic` | Any number of items | All items from the start to the end of the scenario. Only applicable to `stations.next`. |

#### 4.4.2 InputCommand Capabilities

| Key | Value | Description |
| :--- | :--- | :--- |
| `input.command.*` | `bool` | `*` is a command type specified in §6.1. |
| `input.button.*` | `bool` | `*` is a control used with the SetButton command. Standard SetButton controls are defined in §6.2 and §6.3. |

### 4.5 `vocabularies`

Sim-specific overrides as a list of key-value pairs. Each section is nullable: `null` means no overrides apply and consumers fall back to the defaults published in this spec.

| Section | Target to Modify | Keys | Values |
| :--- | :--- | :--- | :--- |
| `lamps` | Lamp name/index mapping (see §5.7) | `string`. Lamp name as text. | `int`. Lamp array index. |
| `signalPhase` | Signal aspect names (see §5.9) | `string`. Signal index number as text. | `string`. Signal code (e.g., "R"). |
| `signalPhaseSpeed` | Signal speed table (see §5.9) | `string`. Signal index number as text. | `double \| null`. Speed in km/h. |
| `transponders` | Transponder categories (see §5.9) | `string`. Sim-native code number (e.g., BVE beacon type) as text. | `string`. Human-readable name. |

An example of the `signalPhaseSpeed` section is shown below:

```jsonc
    "signalPhaseSpeed": {
      "1": 0,
      "2": 25,
      "3": 55,
      "4": 80,
      "6": 110
    },
```

**Note:**

- Producers MAY add new values in all `vocabularies` and override default values in `signalPhaseSpeed`.
- For interoperability, the existing names in `lamps`, `signalPhase`, and `transponders` MUST NOT be changed.
- When any `vocabularies` are changed within a scenario, the `scenarioId` MUST also be refreshed to prompt the consumer to reload them.

## 5. OutputDataFrame

Sent per-frame (~10 Hz / 100 ms typical, sim MAY emit faster or slower). Every core section key is structurally present (even when empty); fields within sections MAY be null.

```jsonc
{
  "schemaVersion": "2.0",
  "kind": "OutputDataFrame",
  "scenarioId": "...",
  "sentAt": "2026-06-25T14:23:17.250Z",

  "time": {
    /* ... */
  },
  "diagram": {
    /* ... */
  },
  "stations": {
    /* ... */
  },
  "physics": {
    /* ... */
  },
  "controllers": {
    /* ... */
  },
  "doors": {
    /* ... */
  },
  "lamps": {
    /* ... */
  },
  "ats": {
    /* ... */
  },
  "signals": {
    /* ... */
  },
  "speedLimits": {
    /* ... */
  },
  "cars": {
    /* ... */
  },
  "switches": {
    /* ... */
  },
  "gameState": {
    /* ... */
  },

  "extensions": {
    // Optionals
    "bve:beaconRing": {
      /* ... */
    },
    "bve:atsPanelArray": {
      /* ... */
    },
  },
}
```

### 5.1 `time`

```jsonc
{
  "sim": "2026-09-06T15:00:00", // ISO datetime, local to scenario
  "elapsed": 412.5, // seconds since scenario start; monotonic
  "tick": 1650, // frame counter; increments each emit
}
```

### 5.2 `diagram`

Permissive: adapters fill what the sim natively knows. Heuristic derivation is NOT prescribed; consumers MAY compute derived values locally if desired.

```jsonc
{
  "trainNumber": "1234A", // string | null : TC diaName; BVE: parsed from ScenarioInfo.Title
  "boundFor": "館浜", // string | null : TC native; BVE: title-parse if possible
  "serviceType": "普通", // string | null : TC native; BVE: title-keyword match
  "direction": null, // 'Upbound' | 'Downbound' | null: LineDirection
  "runNumber": null, // string | null : sim-native only; not derived
}
```

Consumers compute "remaining distance to terminus" as `stations.list[last].fromStartDistance - physics.fromStartDistance` when needed.

### 5.3 `stations`

```jsonc
{
  "list": [
    {
      "index": 0, // position of the station in the list
      "name": "中京",
      "fromStartDistance": 0, // meters from scenario start; always present
      "absoluteDistance": 35403.2, // meters | null: absolute kilometer-post (キロ程);
      "doorSide": 1, // int: direction the doors open (see §5.6); 3 when the side cannot be determined
      "stopType": "PassengerStop", // 'PassengerStop' | 'OperationStop' | 'Passing' | null
      "arrival": null,
      "departure": "2026-09-06T10:00:00",
      "stopPositionName": "下り1番線", // string | null: track used at a station (着発線)
      "trackSectionName": null, // string | null: operation route (運転線路)
      "remarks": null, // string | null: notes (usually by the driver) on timetable that do not correspond to the other fields
      "entrySpeed": null, // double | null: reference speed in km/h
      "exitSpeed": null, // double | null: reference speed in km/h
      "isTimeTaken": true, // bool | null: timing point (採時駅); null when sim doesn't model it
      "stopPositions": [3, 4, 6], // number[] | null: candidate stop-marker car-counts for the current direction/platform; null when unknown
      "interactions": null // Interaction[] | null: denotes synchronization actions with other trains at the station
    },
    // ... per station
  ],
  "currentIndex": null, // number | null: index of the station the train is currently stopped at
  "nextIndex": 5, // number | null: index of the next station ahead
}
```

`name` MUST be the station's display name **only**, with no station codes or numbering (e.g. `"品川"`, never `"KK01 品川"`, `"品川(JK20)"`, or `"KK01"`). Like all strings it is emitted as literal UTF-8 with no `\u` escape sequences (see the String encoding note in §3.1).

`doorSide` uses the `SideOpened` int convention shared with the per-car doors in §5.6 and is never `null`: producers that cannot determine the side MUST emit `3` (open, side unknown). Producers MAY derive this heuristically, even if limited to `0` (closed) and `3`.

`arrival` and `departure` times MUST be written in ISO 8601 local datetime. Note that times past 24:00:00 are NOT allowed.

`stopPositionName` and `trackSectionName` SHOULD be written in a simple manner such that it is easily machine readable. When in doubt, refer to real timetables.

`entrySpeed` and `exitSpeed` are speeds shown on timetables or electronic driving aids. They are usually the speed limits on switches/points.

`isTimeTaken`: bool | null: timing point (採時駅); null when the sim doesn't model it. Producers that derive this heuristically SHOULD report `false` rather than `null` when time data is present but no real arrival/departure applies at this station.

Each `Interaction` has the following data structure (example data shown):

```jsonc
{
  "interactionType": "ExchangeMovement", // 'Connecting' | 'ExchangeMovement' | 'Transfer' | 'Wait' | 'Unknown'
  "trainNumber": "724A", // string | null
  "destination": "大手橋", // string | null
  "track": "上り1番線", // string | null
  "arrival": null, // string | null
  "departure": "2026-09-06T07:48:10", // string | null
  "stopType": "Passing" // same possible values as in station list
}
```

Interaction types are shown in the table below.

| Value | JP | Meaning |
| :--- | :--- | :--- |
| `Connecting` | 接 | Passengers can change to another train that is already stopped at the station. |
| `ExchangeMovement` | 交, X | Wait for a train to clear the tracks ahead. Has a higher priority for display than `Connecting` and `Transfer`. |
| `Transfer` | 連 | Passengers can change to another train that has not arrived at the station. |
| `Wait` | 待 | Wait for a faster train to pass from behind. |
| `Unknown` | | Interaction cannot be determined, or is not implemented. |

Consumers MAY derive full station records + live distance to next via lookup:

```js
const next =
  stations.nextIndex != null ? stations.list[stations.nextIndex] : null;
const distanceToNext =
  next != null ? next.fromStartDistance - physics.fromStartDistance : null;
```

Total route distance is only guaranteed to be available when `SimulatorProfile.capabilities['stations.next']` is `MultiStatic`.

### 5.4 `physics`

```jsonc
{
  "speed": 78.4, // km/h; train-level; always present
  "fromStartDistance": 12345.6, // meters traveled from scenario start point; always present
  "absoluteDistance": 47823.6, // meters | null: absolute kilometer-post position on the route (キロ程)
  "curveRadius": -500.0, // meters | null: TRAIN CREW doesn't expose; negative for left turns, positive for right turns, 0 for straights
  "gradient": null, // ‰ | null: old versions of BVEEx doesn't expose
  "mrPressure": 740.0, // kPa; main reservoir is train-level; always present
  "erPressure": 0.0, // kPa | null; equalizing reservoir is train-level; null when the sim doesn't model it
  "totalLoadMass": null, // kg | null
}
```

- `fromStartDistance` is always present: meters traveled since the scenario started. Monotonically increasing during normal operation (decreasing only when the train reverses).
- `absoluteDistance` is the official surveyed kilometer-post position (キロ程). Useful for cross-route correlation, ATS beacon lookup, and lat-lon mapping. Nullable when the sim only knows scenario-relative distance.
- `curveRadius` and `gradient` SHOULD be exact values at the position of the lead car. Keyframe values are PERMITTED if exact values are unavailable. The producer is free to decide whether extremely large radius corners should be treated as straights, as physics-based systems cannot give true indications of straights.
- `totalLoadMass`: Due to limitations of certain simulators like BVE, freight mass may be part of the unladen mass value, and in such cases it MUST NOT be added to the load mass. In addition, the total load mass is only equal to the sum of per-car values when `SimulatorProfile.capabilities[physics.mass]` is All.

Per-bogie BC pressure and motor current live in `cars.list[...].bogies`; each field sits at the level of its physical equipment/sensor.

### 5.5 `controllers`

```jsonc
{
  "powerNotch": 2, // TC Pnotch / BVE Handles.PowerNotch; 0-100 percent when unnotched; negative = power-handle holding-brake position
  "brakeNotch": 0, // TC Bnotch / BVE Handles.BrakeNotch; 0-100 percent when unnotched; >= ebNotch = EB; negative = brake-handle holding-brake position
  "reverser": 1, // int: -1=Reverse, 0=Neutral, 1=Forward
  "ato": null, // { active: bool, notch: int | null } | null
  "tasc": null, // { active: bool, notch: int | null, inching: bool } | null
  "deadman": null, // 'Hand' | 'Foot' | 'EB' | null: which channel is currently engaged
}
```

- On an unnotched handle, non-holding `powerNotch` and service `brakeNotch` values are integers from `0` to `100` giving the percentage applied (`0` = released, `100` = full service application). When `brakeNotches = 0`, EB is declared as `ebNotch = 101`, one after `100`.
- Negative `powerNotch` values (`-1..-pHoldingBrakeNotches`) represent power-handle holding-brake positions, before N and power application.
- Negative `brakeNotch` values (`-1..-bHoldingBrakeNotches`) remain reserved for brake-handle holding-brake positions, after N and just before brake application. Positive `brakeNotch` values below `ebNotch` are service brake notches or percentages and are not shifted by `bHoldingBrakeNotches`.
- For raw brake values (`controllers.brakeNotch` and `SetBrakeNotch`), any raw value `>= ebNotch` represents EB regardless of train type. Producers MUST preserve the raw value. When `ebNotch` is `null`, no per-vehicle EB threshold is defined.
- `ato` is non-null when an Automatic Train Operation system is engaged on the train. `notch` (optional) is the notch ATO is asserting.
- `tasc` (定位置停止装置) is non-null when Train Automatic Stop Control is engaged for the upcoming stop. `active` is true when TASC is in control of brake assertion; `inching` is true when TASC is in its final low-speed alignment phase (small repeated adjustments to align with the platform stop marker). `notch` (optional) is the notch TASC is asserting.

Note: `reverser` is an int with convention `-1 = Reverse, 0 = Neutral, 1 = Forward`. TC natively emits values outside this range (e.g. `-2` is a brake-priority-selector toggle that isn't a real-train reverser feature): Rudolf adapters MUST clamp non-standard values to the nearest natural reverser position (or omit/keep last value) rather than passing through. Consumers MAY assume reverser is always in `{-1, 0, 1}`.

#### Raw notch values

Single-handle mascon (`pHoldingBrakeNotches = 0`, `bHoldingBrakeNotches = 1`, P5, B7, `ebNotch = 8`):

| Position | Value                 | `controllers` field        |
| -------- | --------------------- | -------------------------- |
| EB       | `>= ebNotch` (`>= 8`) | `brakeNotch`               |
| B7       | 7                     | `brakeNotch`               |
| B6       | 6                     | `brakeNotch`               |
| B5       | 5                     | `brakeNotch`               |
| B4       | 4                     | `brakeNotch`               |
| B3       | 3                     | `brakeNotch`               |
| B2       | 2                     | `brakeNotch`               |
| B1       | 1                     | `brakeNotch`               |
| 抑速     | -1                    | `brakeNotch`               |
| N        | 0                     | `powerNotch`, `brakeNotch` |
| P1       | 1                     | `powerNotch`               |
| P2       | 2                     | `powerNotch`               |
| P3       | 3                     | `powerNotch`               |
| P4       | 4                     | `powerNotch`               |
| P5       | 5                     | `powerNotch`               |

Two handles with a manual holding brake on the power handle (`pHoldingBrakeNotches = 2`, `bHoldingBrakeNotches = 0`, P5, B7, `ebNotch = 8`):

| Handle       | Position | Value                 | `controllers` field |
| ------------ | -------- | --------------------- | ------------------- |
| Brake handle | EB       | `>= ebNotch` (`>= 8`) | `brakeNotch`        |
| Brake handle | B7       | 7                     | `brakeNotch`        |
| Brake handle | B6       | 6                     | `brakeNotch`        |
| Brake handle | B5       | 5                     | `brakeNotch`        |
| Brake handle | B4       | 4                     | `brakeNotch`        |
| Brake handle | B3       | 3                     | `brakeNotch`        |
| Brake handle | B2       | 2                     | `brakeNotch`        |
| Brake handle | B1       | 1                     | `brakeNotch`        |
| Brake handle | N        | 0                     | `brakeNotch`        |
| Power handle | 抑速2    | -2                    | `powerNotch`        |
| Power handle | 抑速1    | -1                    | `powerNotch`        |
| Power handle | N        | 0                     | `powerNotch`        |
| Power handle | P1       | 1                     | `powerNotch`        |
| Power handle | P2       | 2                     | `powerNotch`        |
| Power handle | P3       | 3                     | `powerNotch`        |
| Power handle | P4       | 4                     | `powerNotch`        |
| Power handle | P5       | 5                     | `powerNotch`        |

### 5.6 `doors`

```jsonc
{
  "allClosed": true,
  "perCar": [
    { "carNo": 1, "sideOpened": 0 },
    { "carNo": 2, "sideOpened": 0 },
    { "carNo": 3, "sideOpened": 1 }, // right side open on this car
    { "carNo": 4, "sideOpened": 3 }, // open, side unknown (e.g. TRAIN CREW)
    // ...
  ],
}
```

`sideOpened` is `int | null`. It uses the same `SideOpened` value space as `stations.list[].doorSide` (including `3` = open, side unknown), but unlike `doorSide` it may be `null`, reserved for the spec-wide "no value" meaning (§3.1):

- `-1` = Left side open
- `0` = Closed (all doors on this car are shut: known closed state)
- `1` = Right side open
- `2` = Both sides open
- `3` = Open, side unknown (sim knows doors are open but can't distinguish L/R)
- `null` = No per-car door value available (spec §3.1)

Notes:

- `allClosed` (train-level bool) stays first-class: it's natively provided by both sims (`TC TrainState.AllClose`, `BVE DoorSet.AreAllClosed`) and is the load-bearing "safe to proceed?" indicator for the HMI.
- TC has only one bool per car (no L/R distinction): TC adapter emits `0` when closed and `3` (open, side unknown) when open (since the side cannot be determined natively). BVE adapter emits real per-side data (`-1`/`1`/`2`).

### 5.7 `lamps`

Lamps store data primarily intended for simple state indicators. Up to 512 slots are available; 128 have predefined meanings or are reserved. Producers MAY define more lamps using `vocabularies`. Consumers can access lamps using their index, and convert from name to index using `vocabularies`.

```jsonc
{
  "values": [
    1, 1, 0, 0, // ... total 512 values
  ],
}
```

**State convention:**

- `0` = off
- `1` = on
- `2+` = vehicle-specific alternative states (blinking, dim, multicolor, …); UI MAY or MAY NOT respect them. Basic HMI that only knows 0/1 SHOULD treat any nonzero as truthy.

**Default vocabulary** (consumers should know these): `doorClose, atsReady, atsBrakeApply, atsOpen, regenerative, ebTimer, emergencyBrake, overload, ato, snowBrake, wheelSlip`.

| Index | Name | Meaning |
| :--- | :--- | :--- |
| 0 | `doorClose` | General state that all doors are closed. |
| 1 | `atsReady` | ATS is working normally. |
| 2 | `atsBrakeApply` | ATS brake application. |
| 3 | `atsOpen` | ATS is disabled. |
| 4 | `regenerative` | Regenerative brake is active. |
| 5 | `ebTimer` | EB device (vigilance/deadman) warning. |
| 6 | `emergencyBrake` | Emergency brake is active. |
| 7 | `overload` | Electrical overload fault. |
| 8 | `ato` | Automatic Train Operation. |
| 9 | `snowBrake` | Snow-resistant brake (耐雪ブレーキ). |
| 10 | `wheelSlip` | Wheel slip. |
| 11..127 | (null) | Reserved. |
| 128..511 | (null) | May be freely defined by the producer. |

**BVE-specific:** A separate array of 1024 integers may be available in `extensions["bve:atsPanelArray"]` for advanced consumers (per-vehicle-plugin debuggers, etc.).

### 5.8 `ats`

```jsonc
{
  "class": "ATS-P", // string | null : TC ATS_Class; BVE: from per-family-profile (v1: usually null)
  "speed": -1, // number | null : current ATS speed limit. -1 = free (unlimited); null = blank display; otherwise km/h
  "state": "P接近", // string | null : TC ATS_State (rich); BVE v1: 'EB' or null
  "richState": [], // AtsRichState[]: one object per currently active ATS state
}
```

`ats.speed` convention: `-1` = free (unlimited/ATS not asserting any cap), `null` = display blank (no value to show), any other number = the asserted speed cap in km/h. This replaces TC's "F"-mapped-to-magic-`300` hack and the previous `'free'` string sentinel: all values are now numeric (or null), so consumers don't need union-type handling.

**`richState` structure:** `richState` carries an array of `AtsRichState` objects. Each `AtsRichState` object represents a currently active ATS state, including the fields `code`, `name`, `severity`, and `type`. `code` is the sim's raw free-form string (e.g. `"P_APPROACH"`); `name` is the display label (e.g. `"P接近"`); `severity` is `0` (info) / `1` (warning) / `2` (critical), with values above `2` reserved for sim/vehicle-specific custom severities; `type` is the machine-readable category from the vocabulary below.

**`AtsRichStateType` vocabulary:**

| Value           | Japanese Terminology   | Meaning                                                                                                                       |
| --------------- | ---------------------- | ----------------------------------------------------------------------------------------------------------------------------- |
| `SpeedCheck`    | 速度照査               | Flat continuous ceiling speed check; no falling pattern active. Default cruising state when ATS enforces a fixed speed limit. |
| `SignalP`       | 信号パターン           | Falling pattern enforced on a restrictive or stop signal (block, home, or departure signal).                                  |
| `CurveP`        | C信号（京急など）      | Falling pattern enforced on a curve or turnout speed restriction.                                                             |
| `TerminalP`     | 終端パターン           | Falling pattern protecting a track end or overrun-sensitive siding entry.                                                     |
| `PApproach`     | P接近                  | Warning that a falling pattern is being approached; pattern not yet established.                                              |
| `AckPending`    | 確認扱い               | Chime sounding; awaiting driver confirmation before EB applies. Common for ATS-S.                                             |
| `BApplication`  | 常用ブレーキ動作       | Service brake applied by the system (non-emergency).                                                                          |
| `EbApplication` | 非常ブレーキ動作       | Emergency brake applied by the system.                                                                                        |
| `StopP`         | 停車パターン・停通防止 | Falling pattern preventing station overruns and accidental signal passes.                                                     |
| `NotchCut`      | ノッチカット           | Traction power cut off enforced by the system.                                                                                |
| `BIsolated`     | 保安装置開放           | Safety device cut out or isolated by the driver.                                                                              |
| `Failure`       | 故障                   | Fault or error condition reported by the safety device.                                                                       |
| `ModeSelect`    | ATS/ATC切替            | Notice to switch over safety system (ATS/ATC changeover, line ruleset switch, or depot/test mode activation).                 |
| `Other`         | -                      | Unclassified or sim-specific state not covered by the above.                                                                  |

### 5.9 `signals`

```jsonc
{
  "list": [
    {
      "name": "三田場内", // string | null : TC native; BVE: synthesized "SecXXXm"
      "type": "Home", // 'Block' | 'Distant' | 'CallOn' | 'Shunt' | 'Home' | 'Departure' | null
      "phase": 3, // number | null : int with vocabulary (below); 3 = Y here
      "distance": 412, // meters
      "transponders": [
        {
          "category": "Pattern", // see vocabulary below; null = uncategorized
          "code": 1003, // number | null: sim-native beacon type code (BVE Beacon.Type); null if sim doesn't expose
          "speedLimit": 65, // number | null: km/h imposed by this transponder, if applicable
          "distance": 412, // meters; negative = already passed
        },
      ],
    },
  ],
}
```

`list` is ordered **nearest-first** (ascending `distance`), so `list[0]` is the closest signal ahead of the train. The maximum number of items in the list is inferred from `SimulatorProfile.capabilities['signals.next']`, which can be `None`, `Single`, `MultiDynamic`. If undefined, it MUST be treated as `None`. Note that `MultiStatic` cannot be used.

**Default transponder category vocabulary:**

| Category  | Meaning                                                                                             |
| --------- | --------------------------------------------------------------------------------------------------- |
| `Pattern` | Pattern source transponder (ATS-P/ATS-Pn pattern; speed limit derived from upcoming signal aspect). |
| `Signal`  | Signal transponder (ATS-S, SN, SW conveying R/Y/G info to the cab).                                 |
| `TASC`    | TASC/stop-position marker (read by TASC for platform alignment).                                    |
| `Other`   | Recognized but doesn't fit any specific category.                                                   |
| `null`    | Uncategorized/unknown.                                                                              |

`category` is what HMI UIs switch-case on for rendering. `code` is the sim-native int (e.g. BVE's `Beacon.Type`); preserved verbatim so advanced consumers can do exact-match lookups. `SimulatorProfile.vocabularies.transponders` maps `code` → human-readable string when the sim/route author has registered meanings. Adapters that can't categorize MUST emit `category: null` rather than guessing: leave inference to consumers that have route-specific knowledge.

**Default signal phase vocabulary:**

| Index | Code                   | Japanese    | Meaning                                                                                         |
| ----- | ---------------------- | ----------- | ----------------------------------------------------------------------------------------------- |
| 0     | :                      | :           | Disabled/broken/no signal info available (distinct from R, which is a deliberate "stop" aspect) |
| 1     | R                      | 停止        | Stop                                                                                            |
| 2     | YY                     | 警戒        | Restricted/Warning (~25 km/h)                                                                   |
| 3     | Y                      | 注意        | Caution (~45 km/h)                                                                              |
| 4     | YG                     | 減速        | Reduced (~65 km/h)                                                                              |
| 5     | YGF                    | 抑速/YG点滅 | YG flashing/yokusoku (Keikyu, Keisei, ~75-105 km/h)                                             |
| 6     | G                      | 進行        | Proceed (line speed)                                                                            |
| 7     | GG                     | 高速進行    | High-speed proceed (Hokuetsu, Shinkansen)                                                       |
| 8+    | (sim/vehicle-specific) |             | Per SimulatorProfile.vocabularies.signalPhase                                                   |

Indexing rationale: `0` is reserved for "disabled/unknown/no signal info" so consumers can distinguish a _non-functional_ signal from a deliberate R aspect (which is a real instruction, not the absence of one). Within the proceed-ordered range `1..7`, indices increase with increasing permissiveness: each higher number is at-least-as-permissive as the previous, with YGF correctly slotted between YG (65 km/h) and G (line speed) since it grants 75-105 km/h on the private railways that use it.

BVE adapter MUST add `+1` to `Section.CurrentSignalIndex` when emitting (BVE's native `0=R` becomes Rudolf's `1=R`, etc.). The 15-route corpus survey validated BVE's native indices 0-4, which under Rudolf transposition become 1-5. Routes using non-default meanings (e.g. a route emitting BVE-native `4` to mean YGF rather than G) override via `SimulatorProfile.vocabularies.signalPhase`.

**Default signal-phase-speed table:**

| Phase index | Default km/h | Notes                                                 |
| ----------: | -----------: | ----------------------------------------------------- |
|           0 |         `-1` | Disabled/unknown; no cap to display                   |
|           1 |          `0` | R (stop)                                              |
|           2 |         `25` | YY (~25 km/h)                                         |
|           3 |         `45` | Y (~45 km/h)                                          |
|           4 |         `65` | YG (~65 km/h)                                         |
|           5 |         `90` | YGF (centre of 75–105 km/h range)                     |
|           6 |         `-1` | G (no inherent cap; line speed)                       |
|           7 |         `-1` | GG (no inherent cap; high-speed proceed)              |
|          8+ | (no default) | Producers publish via `vocabularies.signalPhaseSpeed` |

**Value convention for `vocabularies.signalPhaseSpeed`:**

- `n ≥ 0`: the km/h speed cap imposed by this aspect.
- `-1`: unlimited (no inherent cap; line speed or route-defined maximum).
- `null`: unknown (phase exists but no speed value is available).

Consumers compute the effective phase speed via `vocab?.signalPhaseSpeed?.[String(phase)] ?? defaults[phase]`, where the `?? defaults[phase]` fallback fires only on a _missing key_, not on an explicit `null` value.

### 5.10 `speedLimits`

```jsonc
{
  "current": 90, // km/h; -1 = no posted limit (unlimited section)
  "currentType": "SpeedLimit", // 'Signal' | 'SpeedLimit' | 'Restriction' | null
  "next": [
    // Array<{ limit, distance, type }> | null: upcoming changes, nearest first. null when none known.
    {
      "limit": 65, // km/h; -1 = no posted limit (unlimited section)
      "distance": 412,
      "type": "Signal", // 'Signal' | 'SpeedLimit' | 'Restriction' | null
    },
    // ...further upcoming changes, when the producer knows them
  ],
}
```

`type`/`currentType` vocabulary:

- `'SpeedLimit'`: the line's posted base speed limit (permanent civil-engineering limit at this location)
- `'Signal'`: a limit imposed by an upcoming signal aspect (e.g. ATS-P pattern derived from a Y signal ahead)
- `'Restriction'`: a temporary or operational restriction (curve restriction, weather-related slow order, work zone, station-approach restriction, special-event slow)
- `null`: type unknown or unclassified (sim has the limit value but not its origin)

**`next` ordering and completeness:** `next` is an array of upcoming speed-limit changes ordered **nearest-first** (ascending `distance`), so `next[0]` is the closest change ahead. It is `null` when the sim knows of no upcoming change, never an empty array. A producer that only knows the immediate next change emits a single-element array; a producer that knows the whole forward sequence emits every upcoming change. Which of the two a producer does is declared in `SimulatorProfile.capabilities['speedLimits.next']` as a `NextItemArrayType` value (§4.4.1): `Single` = only the immediate next change; `MultiDynamic` = the full forward sequence; `None` or absent = unsupported. `MultiStatic` is not supported.

### 5.11 `cars`

Per-car DYNAMIC state. Static per-car data (model, hasMotor/Cab/Pantograph, cabDirection, pantographType, pantographDirection, length) lives in `SimulatorProfile.vehicle.cars`: NOT duplicated per-frame.

Each entry in the list corresponds to one car. The cars are ordered left to right according to how they are displayed.

```jsonc
{
  "list": [
    {
      "carNo": 1,
      "occupancyRate": null, // passenger percentage filled (may exceed 100%) | null : TC native; BVE: null
      "loadMass": null, // kg | null
      "bpPressure": null, // kPa | null: brake pipe pressure; null if not provided or the car doesn't use BP
      "sapPressure": null, // kPa | null: straight air pipe pressure; null if not provided or the car doesn't use SAP
      "auxPressure": null, // kPa | null: auxiliary reservoir pressure; null if not provided or the car doesn't have an auxiliary reservoir
      "faults": [], // CarFault[] | null: empty = normal; null = not modeled (cars.faults capability)
      "bogies": [ // index-aligned with SimulatorProfile.vehicle.cars[...].bogies; null = not modeled
        { "position": "Left", "bcPressure": 307.4, "amperage": 62, "faults": [] },
        // kPa | null: BC pressure of this bogie (sensor lives at bogie level)
        // A | null: motor current of this bogie
        { "position": "Right", "bcPressure": 307.4, "amperage": 62, "faults": [] }
      ]
    },
    // ...
  ],
}
```

Per-car-physics realness is declared in `SimulatorProfile.capabilities['physics.perCar']`: `'None'` | `'FirstCarOnly'` | `'All'`. If `FirstCarOnly`, only the first index contains data and all others are undefined, and `carNo` might not match the arrangement of the actual train.

`occupancyRate` (混雑率) SHOULD be based on the [definition](https://www.mlit.go.jp/tetudo/toshitetu/03_04.html) by the Japanese Ministry of Land, Infrastructure and Transport.

`loadMass` is the per-car live load when `SimulatorProfile.capabilities['physics.mass']` is `All`. Due to limitations of certain simulators like BVE, freight mass may be part of the unladen mass value instead of the load mass.

`faults` lists faults of body/roof/cab-mounted equipment on the car. Empty array = normal; non-empty = one or more active faults; `null` (or omission) when the sim does not model them (`cars.faults` capability absent/false). Multiple simultaneous faults MAY be reported; array order carries no meaning; duplicates MUST NOT be emitted. `faults` describes the CURRENT state only; failure history and repair workflows are out of scope. New members MAY be appended in minor versions; consumers MUST ignore unknown members. `Traction` exists at car level so simple sims can flag a traction-system fault without bogie modeling; sims with per-bogie resolution SHOULD use `bogies[].faults` with `BogieFault.Traction` instead.

`CarFault` value space:

| Value | Description |
| :--- | :--- |
| `Door` | Doors (ドア故障). |
| `Pantograph` | Pantograph (パンタグラフ異常), including persistent dewirement (離線). |
| `Traction` | Traction equipment, car-level (主回路関連の故障). |
| `Brake` | Brake control equipment (ブレーキ装置異常): BCU, sticking. |
| `Compressor` | Air compressor (空気圧縮機異常, CP). |
| `AuxiliaryPower` | Auxiliary power supply (補助電源装置異常, SIV). |
| `SafetyDevice` | Onboard safety device (保安装置異常): ATS/ATC equipment. |
| `Monitor` | Monitor system (モニタ装置異常). |
| `TrainRadio` | Train radio (無線異常). |
| `AirConditioner` | Air conditioning (空調装置異常). Comfort-only. |
| `Other` | Unclassified or sim-specific (その他). |

`bogies` carries per-bogie runtime state. When non-null it MUST be index-aligned with `SimulatorProfile.vehicle.cars[...].bogies` (same length, same left-to-right order). `bcPressure` is the brake cylinder pressure of the bogie; `amperage` is the motor current of the bogie (reported at bogie level because motors are mounted on bogies and some designs, e.g. monomotor bogies on electric locomotives, mechanically link axles). Producers with only per-car resolution SHOULD emit the car value on every bogie of the car. A shared `Jacobs` bogie appears only in its owner's listing (the car on the bogie's left); its dynamic values exist once, so no cross-car consistency or dedupe rule is needed. `faults` on a bogie is scoped to bogie-mounted equipment (motors, axles, brakes, collector shoe). The `Brake` members at both levels split by physical location: car-level `CarFault.Brake` is brake CONTROL equipment (BCU, control-side), bogie-level `BogieFault.Brake` is the per-bogie mechanical brake (dragging, sticking, rigging). `BogieFault` has no body-equipment members (those are car-level). Axle-level runtime data is not part of the spec; wheel-level states may be added in a future minor version.

`BogieFault` value space:

| Value | Description |
| :--- | :--- |
| `Traction` | Traction motors mounted on this bogie (主電動機). |
| `Brake` | Brake equipment mounted on this bogie (台車ブレーキ): dragging/stuck brake, rigging fault. Control-side faults use `CarFault.Brake`. |
| `CollectorShoe` | Collector shoe sheered/damaged (集電靴の破損・脱落); third-rail vehicles. |
| `Other` | Unclassified or sim-specific (その他). |

### 5.12 `switches`

```jsonc
{
  "hornAir": false,
  "hornElectric": false,
  "buzzerDriver": false, // driver-initiated (to conductor)
  "buzzerConductor": false, // conductor-initiated (to driver)
  "headlights": false, // bool: true when headlights are on (use `highBeam` to distinguish low/high beam)
  "highBeam": false,
  "wiper": null, // 'Off' | 'Intermittent' | 'Low' | 'High' | null
}
```

### 5.13 `gameState`

Sim/game meta-state: NOT train state.

```jsonc
{
  "screen": "MainGame", // 'MainGame' | 'Pause' | 'Loading' | 'Menu' | 'Result' | 'Title' | 'NotRunning' | 'Other'
  "crewRole": "Driver", // 'Driver' | 'Conductor' | 'Both' | 'Others' | null
  "driveMode": "Scored", // 'Scored' | 'Unscored' | 'Other' | null
  "isOneman": false, // TC native; BVE: title-parse or false default
}
```

### 5.14 Extensions

Extensions live under `extensions.<namespace>:<concern>`. The namespace is the sim id (`bve`, `traincrew`) or a vendor id; the concern names what the block contains.

Conventions:

- Each extension is a typed object with its own `v` semver
- Consumers MAY ignore unknown extensions
- Producers SHOULD NOT use extensions for things that fit a core section

Examples (defined by adapter authors, not Rudolf core):

```jsonc
"bve:beaconRing": {
  "list": [
    { "type": 1003, "passedAt": 12300.1, "data": 5, "optional": 0 }
  ]
}

"bve:atsPanelArray": {
  "raw": [0, 0, 1, 0, 1, /* ... 1019 more ... */]
}

"traincrew:ato": {
  "active": true,
  "notch": -3,
  "targetSpeed": 65
}
```

## 6. InputCommand

Consumer → sim. One command per InputCommand document (batching is an explicit future extension if needed). Producers SHOULD only send commands that the SimulatorProfile.capabilities declares supported.

```jsonc
{
  "schemaVersion": "2.0",
  "kind": "InputCommand",
  "scenarioId": "51a35aec-d930-455f-a8fa-58f686f87254",
  "sentAt": "2026-06-25T14:23:17.350Z",
  "sequenceNumber": 1042, // long: monotonic per consumer; for ordering/idempotency
  "command": {
    "kind": "SetNotch",
    "value": -2,
  },
}
```

### 6.1 Command types

All commands are discriminated by `command.kind`. The set:

| Kind            | Payload                                           | Semantics                                                                                                                                                                                                                                                                     |
| --------------- | ------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `SetNotch`      | `{ value: int, relative?: bool }`                 | Combined notch for a single-handle mascon. When `relative` is `false` (the default), `value` is absolute: `0` selects N; positive values select power (`+1..+powerNotches` when notched, or `+1..+100` percent when `powerNotches = 0`); negative values select the brake side. Values `-1..-b` (where `b` is `bHoldingBrakeNotches`) are reserved for holding-brake positions, and service brake values start at `-(b+1)` (`-(b+1)` = B1 or 1%, through `-(b+100)` = 100% when `brakeNotches = 0`). When `ebNotch` is non-null, the vehicle EB threshold for absolute commands is `-(ebNotch + bHoldingBrakeNotches)`, and any `value` at or below that threshold selects Emergency. When `ebNotch` is `null`, no per-vehicle EB threshold is defined. When `relative` is `true`, `value` is a signed delta in the same units. `SetNotch` ignores power-handle holding-brake positions (`pHoldingBrakeNotches`), which remain exclusive to `SetPowerNotch`. The existing sentinel `EB = -999` (any `value <= -999`) still selects Emergency regardless of train type, including when `relative` is `true`, and is merely a fallback value a consumer can rely on when it does not know `ebNotch` or prefers a fixed value; it is not the only way to request EB. Use a native sim-specific function for single-handle vehicles if available; otherwise set power and brake separately using only zero or positive positions. |
| `SetPowerNotch` | `{ value: int }`                                  | Power handle position (int) for two-handle vehicles. Positive values select power notches, 0 cuts power, and negative values (`-1..-pHoldingBrakeNotches`) select power-handle holding-brake positions (e.g. TRAIN CREW 抑速). When `powerNotches = 0`, nonnegative values from 0 to 100 specify the requested percentage applied. |
| `SetBrakeNotch` | `{ value: int }`                                  | Brake handle position (int) for two-handle vehicles. Positive values below `ebNotch` select service brake notches (or percentages `1..100` when `brakeNotches = 0`), `0` releases brakes, and negative values (`-1..-bHoldingBrakeNotches`) remain reserved for brake-handle holding-brake positions. Any raw value `>= ebNotch` selects EB regardless of train type, and producers MUST preserve the raw value. When `brakeNotches = 0`, EB is declared as `ebNotch = 101`, one after `100`. When `ebNotch` is `null`, no per-vehicle EB threshold is defined. |
| `SetBrakeSAP`   | `{ kPa: double }`                                 | Target SAP pressure for an electromagnetic direct brake. Service braking covers `0` to `sapMaxServicePressure`; emergency braking is `sapEbPressure` (e.g. `410`, illustrative only). All other values MUST be rejected according to the vehicle's capabilities. |
| `SetReverser`   | `{ value: int }`                                  | Reverser position. `-1` = Reverse, `0` = Neutral, `1` = Forward. Command with a value outside this range MUST be rejected.                                                                                                                                                                  |
| `SetButton`     | `{ action: string, state: bool }`                 | Generic button. `action` is a `VehicleAction` (§6.2) or `GameAction` (§6.3) name, or a custom action string. Custom/non-spec actions are unvalidated passthrough, gated by `capabilities['input.button.<action>']`.                                                           |
| `SetWiper`      | `{ state: 'Off'\|'Intermittent'\|'Low'\|'High' }` | Wiper position.                                                                                                                                                                                                                                                               |
| `SetAtoNotch`   | `{ value: int }`                                  | ATO notch suggestion. Per TC semantics: when notch > 0, applied only if manual notch is N; when notch < 0, max(manual, ato) applied.                                                                                                                                          |
| `SetDeadman`    | `{ method: 'Hand'\|'Foot'\|'EB', holding: bool }` | Deadman switch state per channel.                                                                                                                                                                                                                                             |

Producers MUST set fields described as such; OPTIONAL fields use a `default behavior` documented per-command.

Producers MUST throw an exception (or closest equivalent for the programming language used) when receiving an unknown command.

> **`SetNotch` Emergency threshold and sentinel.** For absolute single-handle commands (`relative` is `false`, the default), when `ebNotch` is non-null, the vehicle EB threshold is `-(ebNotch + bHoldingBrakeNotches)`. Any value at or below that threshold selects Emergency. When `ebNotch` is `null`, no per-vehicle EB threshold is defined. The existing sentinel `EB = -999` (any `value <= -999`) still selects Emergency, including when `relative` is `true`, and is merely a fallback value a consumer can rely on when it does not know `ebNotch` or prefers a fixed value. The sentinel is not the only way to request EB.
>
> **Custom `SetButton` actions.** `VehicleAction` (§6.2) and `GameAction` (§6.3) are the spec vocabularies whose members serialize to the `action` string. Actions outside that vocabulary travel through the same string field via a separate custom-action method, and are unvalidated passthrough; a sim declares support with `capabilities['input.button.<action>']`.

#### SetNotch example mapping

Single-handle mascon with `powerNotches = 5`, `brakeNotches = 7`, `bHoldingBrakeNotches = 1`, and `ebNotch = 8` (EB threshold `-(ebNotch + bHoldingBrakeNotches) = -9`):

| `SetNotch.value` | Result |
| ---------------- | ------ |
| `-9` or lower (including `-999` sentinel) | Emergency |
| `-8` | B7 |
| `-7` | B6 |
| `-6` | B5 |
| `-5` | B4 |
| `-4` | B3 |
| `-3` | B2 |
| `-2` | B1 |
| `-1` | 抑速 |
| `0` | N |
| `1` | P1 |
| `2` | P2 |
| `3` | P3 |
| `4` | P4 |
| `5` | P5 |

`SetPowerNotch` and `SetBrakeNotch` use the raw notch values defined in §5.5. `SetNotch` matches the physical single-handle mascon mapping exactly, as shown in the table above.

When `bHoldingBrakeNotches` is greater than 1, all holding-brake positions sit between N and B1. For example, with `bHoldingBrakeNotches = 2`, setting `SetNotch.value` to `-1` or `-2` selects holding-brake positions, and B1 starts at `-3`.

### 6.2 VehicleAction enum

Physical cab/train controls used with `SetButton`. Vocabulary derived from the TRAIN CREW SDK with cleaner naming. Each entry has a known semantic; sims might not support all: consult `SimulatorProfile.capabilities['input.button.<action>']`. Notch is no longer a button action; use `SetNotch` (§6.1). Renamed from the old `InputAction`: `Broadcast` → `InCarBroadcast`, `LightLow` → `HeadLightLow`.

- `EBReset`: reset the EB/deadman alarm (EB復帰)
- `GradientStart`: engage the gradient-start / anti-rollback switch (勾配起動スイッチ)
- `SafetyBrake`: safety-brake switch (保安ブレーキ)
- `SnowBrake`: snow-resistance brake switch (耐雪ブレーキ)
- `HornAir`: air horn (空気笛)
- `HornElectric`: electric horn (電気笛)
- `Buzzer`: cab buzzer (合図ブザー)
- `BoardingPrompt`: boarding-prompt buzzer (乗降促進)
- `InCarBroadcast`: in-car announcement / PA (車内放送), was `Broadcast`
- `DoorOpenLeft`: open the left-side passenger doors (左ドア開)
- `DoorCloseLeft`: close the left-side passenger doors (左ドア閉)
- `DoorOpenRight`: open the right-side passenger doors (右ドア開)
- `DoorCloseRight`: close the right-side passenger doors (右ドア閉)
- `DoorReopen`: re-open/re-close switch after an interrupted closure (再開閉SW)
- `DoorKey`: door-switch key operation (ドアスイッチ鍵)
- `PartialDoor`: 3/4-door partial-open switch (3/4閉スイッチ)
- `DoorCut`: door cut-out switch (ドアカットSW)
- `HeadLightLow`: dim the headlight / low beam (前灯減光), was `LightLow`
- `HeadLight`: headlight switch (前照灯SW)
- `CabinLight`: passenger-cabin light switch (客室灯SW)
- `CrewRoomLight`: crew-room light switch (乗務員室灯SW)
- `InstrumentLight`: instrument/meter light switch (計器灯SW)

### 6.3 GameAction enum

Camera/view/UI/sim-meta actions used with `SetButton`. These are optional; consumers SHOULD NOT depend on any of them being supported; consult `SimulatorProfile.capabilities['input.button.<action>']`.

**Camera / view:**

- `ExteriorView`: toggle the exterior/external view (外部視点切替)
- `DriverAlternateView`: driver alternate viewpoint
- `ConductorAlternateView`: conductor rear-confirmation view (後方確認)
- `LeftWindowView`: look out of the left window
- `RightWindowView`: look out of the right window

**Simulator UI:**

- `TogglePauseMenu`: toggle the pause menu
- `ToggleDiagramDisplay`: toggle the diagram/schedule display (スタフ表示)
- `ToggleGUI`: toggle the in-game UI (画面表示)
- `ToggleCrewDoor`: toggle the crew door
- `ToggleCrewWindow`: toggle the crew window

## 7. Wire transport

Rudolf defines the document shapes but is **transport-agnostic**.

Recommended transports:

- HTTP
- WebSocket/Socket.IO
- Shared memory (Windows)

## 8. Example payloads

### 8.1 SimulatorProfile (TRAIN CREW)

```json
{
  "schemaVersion": "2.0",
  "kind": "SimulatorProfile",
  "scenarioId": "51a35aec-d930-455f-a8fa-58f686f87254",
  "sentAt": "2026-07-02T20:18:18.3444612+00:00",
  "sequence": 1,
  "sim": {
    "name": "TRAIN CREW",
    "version": null,
    "adapterName": "Tanuden.Rudolf.Adapters.TrainCrew",
    "adapterVersion": "0.1.0"
  },
  "scenario": {
    "title": "777",
    "route": "",
    "author": null,
    "scenarioStartTime": "2026-01-01T00:00:00",
    "diagramNumber": "777",
    "boundFor": "館浜",
    "serviceType": "普通"
  },
  "vehicle": {
    "name": "4300",
    "model": "",
    "operator": "",
    "cars": [
      {
        "carNo": 1,
        "model": "4300",
        "hasDriverCab": true,
        "hasConductorCab": true,
        "hasMotor": true,
        "hasPantograph": false,
        "cabDirection": "Right",
        "pantographType": null,
        "pantographDirection": null,
        "length": 20,
        "unladenMass": -1,
        "bogies": [
          { "position": "Left", "axles": [{ "isPowered": true }, {"isPowered": true}] },
          { "position": "Right", "axles": [{ "isPowered": true }, {"isPowered": true}] }
        ]
      },
      {
        "carNo": 2,
        "model": "4300",
        "hasDriverCab": false,
        "hasConductorCab": false,
        "hasMotor": false,
        "hasPantograph": true,
        "cabDirection": null,
        "pantographType": null,
        "pantographDirection": null,
        "length": 20,
        "unladenMass": -1,
        "bogies": [
          { "position": "Left", "axles": [{ "isPowered": false }, {"isPowered": false}] },
          { "position": "Right", "axles": [{ "isPowered": false }, {"isPowered": false}] }
        ]
      },
      {
        "carNo": 3,
        "model": "4300",
        "hasDriverCab": false,
        "hasConductorCab": false,
        "hasMotor": false,
        "hasPantograph": false,
        "cabDirection": null,
        "pantographType": null,
        "pantographDirection": null,
        "length": 20,
        "unladenMass": -1,
        "bogies": [
          { "position": "Left", "axles": [{ "isPowered": false }, {"isPowered": false}] },
          { "position": "Right", "axles": [{ "isPowered": false }, {"isPowered": false}] }
        ]
      },
      {
        "carNo": 4,
        "model": "4300",
        "hasDriverCab": true,
        "hasConductorCab": true,
        "hasMotor": true,
        "hasPantograph": false,
        "cabDirection": "Left",
        "pantographType": null,
        "pantographDirection": null,
        "length": 20,
        "unladenMass": -1,
        "bogies": [
          { "position": "Left", "axles": [{ "isPowered": true }, {"isPowered": true}] },
          { "position": "Right", "axles": [{ "isPowered": true }, {"isPowered": true}] }
        ]
      }
    ],
    "leadCar": 4,
    "totalLength": 80,
    "totalUnladenMass": -1,
    "capabilities": {
      "masconType": "OneHandle",
      "masconBrakeType": "Notched",
      "powerNotches": 5,
      "pHoldingBrakeNotches": 0,
      "brakeNotches": 7,
      "bHoldingBrakeNotches": 0,
      "ebNotch": 8,
      "cpStartPressure": 750,
      "cpStopPressure": 880,
      "cpGaugeMinPressure": 0,
      "cpGaugeMaxPressure": 1000,
      "sapEbPressure": 410,
      "sapMaxServicePressure": 400
    }
  },
  "capabilities": {
    "time.dateKnown": false,
    "physics.gradient": true,
    "physics.curveRadius": false,
    "physics.length": "All",
    "physics.mass": "None",
    "physics.erPressure": false,
    "physics.perCar": "All",
    "ats.richState": true,
    "stations.next": "MultiStatic",
    "speedLimits.next": "Single",
    "signals.next": "Single",
    "cars.bpPressure": false,
    "cars.sapPressure": false,
    "cars.auxPressure": false,
    "cars.faults": true,
    "cars.bogies": true,
    "input.command.SetNotch": true,
    "input.command.SetPowerNotch": true,
    "input.command.SetBrakeNotch": true,
    "input.command.SetBrakeSAP": true,
    "input.command.SetReverser": true,
    "input.command.SetButton": true,
    "input.command.SetWiper": true,
    "input.command.SetAtoNotch": true,
    "input.command.SetDeadman": true
  },
  "vocabularies": {
    "lamps": null,
    "signalPhase": null,
    "transponders": null,
    "signalPhaseSpeed": null
  }
}
```

### 8.2 OutputDataFrame (TRAIN CREW)

```json
{
  "schemaVersion": "2.0",
  "kind": "OutputDataFrame",
  "scenarioId": "51a35aec-d930-455f-a8fa-58f686f87254",
  "sentAt": "2026-07-02T20:19:26.6283871+00:00",
  "time": {
    "sim": "2026-07-02T07:51:50",
    "elapsed": 28310.468,
    "tick": 1650
  },
  "diagram": {
    "trainNumber": "777",
    "boundFor": "館浜",
    "serviceType": "普通",
    "direction": "Downbound",
    "runNumber": "76"
  },
  "stations": {
    "list": [
      {
        "index": 0,
        "name": "日野森",
        "fromStartDistance": 0,
        "absoluteDistance": null,
        "doorSide": -1,
        "stopType": "PassengerStop",
        "arrival": null,
        "departure": "2026-07-02T07:42:00",
        "stopPositionName": "日野森駅1番下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 1,
        "name": "高見沢",
        "fromStartDistance": 1764.1009521484375,
        "absoluteDistance": null,
        "doorSide": 1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T07:44:15",
        "departure": "2026-07-02T07:48:30",
        "stopPositionName": "高見沢駅2番下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 2,
        "name": "水越",
        "fromStartDistance": 3536.20703125,
        "absoluteDistance": null,
        "doorSide": -1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T07:50:45",
        "departure": "2026-07-02T07:51:15",
        "stopPositionName": "水越駅2番下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 3,
        "name": "藤江",
        "fromStartDistance": 4958.06591796875,
        "absoluteDistance": null,
        "doorSide": 1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T07:52:55",
        "departure": "2026-07-02T07:53:25",
        "stopPositionName": "藤江駅2番下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 4,
        "name": "大道寺",
        "fromStartDistance": 7091.56201171875,
        "absoluteDistance": null,
        "doorSide": 1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T07:56:50",
        "departure": "2026-07-02T08:02:00",
        "stopPositionName": "大道寺駅4番下り_併B",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 5,
        "name": "江ノ原信号場",
        "fromStartDistance": 7696.173828125,
        "absoluteDistance": null,
        "doorSide": 1,
        "stopType": "Passing",
        "arrival": null,
        "departure": "2026-07-02T08:02:45",
        "stopPositionName": "江ノ原信号場下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 6,
        "name": "江ノ原",
        "fromStartDistance": 8710.1552734375,
        "absoluteDistance": null,
        "doorSide": -1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T08:03:50",
        "departure": "2026-07-02T08:04:20",
        "stopPositionName": "江ノ原駅下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 7,
        "name": "新野崎",
        "fromStartDistance": 10100.48046875,
        "absoluteDistance": null,
        "doorSide": -1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T08:06:05",
        "departure": "2026-07-02T08:06:35",
        "stopPositionName": "新野崎駅3番下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 8,
        "name": "新井川",
        "fromStartDistance": 11253.4599609375,
        "absoluteDistance": null,
        "doorSide": -1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T08:08:00",
        "departure": "2026-07-02T08:08:30",
        "stopPositionName": "新井川駅下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 9,
        "name": "羽衣橋",
        "fromStartDistance": 12402.4404296875,
        "absoluteDistance": null,
        "doorSide": -1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T08:10:00",
        "departure": "2026-07-02T08:10:30",
        "stopPositionName": "羽衣橋駅下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 10,
        "name": "浜園",
        "fromStartDistance": 13540.25,
        "absoluteDistance": null,
        "doorSide": -1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T08:11:55",
        "departure": "2026-07-02T08:12:25",
        "stopPositionName": "浜園駅下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 11,
        "name": "津崎",
        "fromStartDistance": 15027.8701171875,
        "absoluteDistance": null,
        "doorSide": 1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T08:14:20",
        "departure": "2026-07-02T08:19:00",
        "stopPositionName": "津崎駅4番下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 12,
        "name": "虹ケ浜",
        "fromStartDistance": 17002.970703125,
        "absoluteDistance": null,
        "doorSide": -1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T08:21:05",
        "departure": "2026-07-02T08:21:35",
        "stopPositionName": "虹ケ浜駅下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 13,
        "name": "海岸公園",
        "fromStartDistance": 18963.630859375,
        "absoluteDistance": null,
        "doorSide": -1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T08:23:30",
        "departure": "2026-07-02T08:24:00",
        "stopPositionName": "海岸公園駅下り",
        "trackSectionName": null,
        "remarks": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 14,
        "name": "河原崎",
        "fromStartDistance": 20263.310546875,
        "absoluteDistance": null,
        "doorSide": -1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T08:25:35",
        "departure": "2026-07-02T08:26:05",
        "stopPositionName": "河原崎駅下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 15,
        "name": "駒野",
        "fromStartDistance": 21295.369140625,
        "absoluteDistance": null,
        "doorSide": -1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T08:27:30",
        "departure": "2026-07-02T08:28:00",
        "stopPositionName": "駒野駅3番下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      },
      {
        "index": 16,
        "name": "館浜",
        "fromStartDistance": 23008.150390625,
        "absoluteDistance": null,
        "doorSide": 1,
        "stopType": "PassengerStop",
        "arrival": "2026-07-02T08:30:55",
        "departure": null,
        "stopPositionName": "館浜駅3番下り",
        "trackSectionName": null,
        "remarks": null,
        "entrySpeed": null,
        "exitSpeed": null,
        "isTimeTaken": null,
        "stopPositions": null,
        "interactions": null
      }
    ],
    "currentIndex": null,
    "nextIndex": 3
  },
  "physics": {
    "speed": 55.36149978637695,
    "fromStartDistance": 3703.76904296875,
    "absoluteDistance": 19408.52734375,
    "curveRadius": null,
    "gradient": -1.9993319511413574,
    "mrPressure": 695.1132202148438,
    "erPressure": null,
    "totalLoadMass": null
  },
  "controllers": {
    "powerNotch": 5,
    "brakeNotch": 0,
    "reverser": 1,
    "ato": null,
    "tasc": null,
    "deadman": null
  },
  "doors": {
    "allClosed": true,
    "perCar": [
      {
        "carNo": 1,
        "sideOpened": 0
      },
      {
        "carNo": 2,
        "sideOpened": 0
      },
      {
        "carNo": 3,
        "sideOpened": 0
      },
      {
        "carNo": 4,
        "sideOpened": 0
      }
    ]
  },
  "lamps": {
    "values": [1, 1, 0, 0] /* total 512 items, array shortened here */
  },
  "ats": {
    "class": "普通",
    "speed": 110,
    "state": null,
    "richState": []
  },
  "signals": {
    "list": [
      {
        "name": "下り閉塞193",
        "type": "Block",
        "phase": 6,
        "distance": 62.89793014526367,
        "transponders": [
          {
            "category": null,
            "code": null,
            "speedLimit": 0,
            "distance": 14.965310096740723
          },
          {
            "category": null,
            "code": null,
            "speedLimit": 0,
            "distance": 54.96318817138672
          },
          {
            "category": null,
            "code": null,
            "speedLimit": 30,
            "distance": -35.03458023071289
          }
        ]
      }
    ]
  },
  "speedLimits": {
    "current": 100,
    "currentType": "SpeedLimit",
    "next": null
  },
  "cars": {
    "list": [
      {
        "carNo": 1,
        "occupancyRate": 100,
        "loadMass": null,
        "bpPressure": null,
        "sapPressure": null,
        "auxPressure": null,
        "faults": [],
        "bogies": [
          { "position": "Left", "bcPressure": 0, "amperage": 702.1439208984375, "faults": [] },
          { "position": "Right", "bcPressure": 0, "amperage": 702.1439208984375, "faults": [] }
        ]
      },
      {
        "carNo": 2,
        "occupancyRate": 65.47618865966797,
        "loadMass": null,
        "bpPressure": null,
        "sapPressure": null,
        "auxPressure": null,
        "faults": [],
        "bogies": [
          { "position": "Left", "bcPressure": 0, "amperage": null, "faults": [] },
          { "position": "Right", "bcPressure": 0, "amperage": null, "faults": [] }
        ]
      },
      {
        "carNo": 3,
        "occupancyRate": 77.38095092773438,
        "loadMass": null,
        "bpPressure": null,
        "sapPressure": null,
        "auxPressure": null,
        "faults": [],
        "bogies": [
          { "position": "Left", "bcPressure": 0, "amperage": null, "faults": [] },
          { "position": "Right", "bcPressure": 0, "amperage": null, "faults": [] }
        ]
      },
      {
        "carNo": 4,
        "occupancyRate": 85.71428680419922,
        "loadMass": null,
        "bpPressure": null,
        "sapPressure": null,
        "auxPressure": null,
        "faults": [],
        "bogies": [
          { "position": "Left", "bcPressure": 0, "amperage": 702.1439208984375, "faults": [] },
          { "position": "Right", "bcPressure": 0, "amperage": 702.1439208984375, "faults": [] }
        ]
      }
    ]
  },
  "switches": {
    "hornAir": false,
    "hornElectric": false,
    "buzzerDriver": false,
    "buzzerConductor": false,
    "headlights": false,
    "highBeam": false,
    "wiper": null
  },
  "gameState": {
    "screen": "Pause",
    "crewRole": "Driver",
    "driveMode": "Scored",
    "isOneman": false
  },
  "extensions": {
    "traincrew:trackCircuits": {
      "list": [...]
    },
    "traincrew:otherTrains": {
      "list": [...]
    },
    "traincrew:signals": {
      "list": [...]
    },
    "traincrew:interlocking": {
      "list": [...]
    }
  }
}
```

### 8.3 InputCommand examples

```jsonc
// brake notch to B3
{ "schemaVersion": "2.0", "kind": "InputCommand", "scenarioId": "...", "sentAt": "...", "sequenceNumber": 1042,
  "command": { "kind": "SetBrakeNotch", "value": 3 } }

// air horn press
{ "schemaVersion": "2.0", "kind": "InputCommand", "scenarioId": "...", "sentAt": "...", "sequenceNumber": 1043,
  "command": { "kind": "SetButton", "action": "HornAir", "state": true } }

// air horn release
{ "schemaVersion": "2.0", "kind": "InputCommand", "scenarioId": "...", "sentAt": "...", "sequenceNumber": 1044,
  "command": { "kind": "SetButton", "action": "HornAir", "state": false } }
```
