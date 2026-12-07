# Plant model, file format and material take-off

## Hierarchy

```
SITE                     Site
└─ ZONE                  Zone            a plant area
   ├─ EQUI               Equipment       primitives + nozzles
   │  └─ NOZZ            Nozzle          position, outward direction, nominal bore
   ├─ STRU               Structure       steelwork primitives
   └─ PIPE               Pipe            from-nozzle → waypoints → to-nozzle
```

Each element type exposes only the `Add…` methods for the children it can hold (`Zone.AddPipe`,
`Equipment.AddNozzle`, …), and an element can have only one parent, so an invalid tree cannot be built.

A **pipe's centre line** is its start nozzle, its waypoints and its end nozzle. Because the nozzles are part of
the path, a pipe cannot end in mid-air. Repeated points are merged; a waypoint on a straight line is kept as a
segment break but is not a bend. Bends are direction changes of at least 0.5°.

The pipe's **outside diameter** comes from its nominal bore via the ASME B36.10M table in `PipeSizes`
(DN80 → 88.9 mm, DN100 → 114.3 mm, …). The outside diameter is fixed per size; the schedule changes the wall
thickness and therefore the bore.

## File format

JSON, millimetres, Z up. Comments and trailing commas are allowed. See [the sample](../samples/feed-section.json).

```json
{
  "name": "DEMO-SITE",
  "units": "mm",
  "zones": [{
    "name": "Z-100",
    "equipment": [{
      "name": "T-101",
      "primitives": [{ "type": "cylinder", "from": [0,0,0], "to": [0,0,4000], "diameter": 2400 }],
      "nozzles": [{ "name": "N1", "position": [1200,0,500], "direction": [1,0,0], "bore": 100 }]
    }],
    "structures": [{ "name": "IS-01", "primitives": [{ "type": "box", "min": [...], "max": [...] }] }],
    "pipes": [{
      "name": "P-1001", "bore": 100, "from": "T-101/N1", "to": "P-101/N1",
      "waypoints": [[2000,0,500], [2000,0,700]],
      "valves": [{ "tag": "HV-1001", "type": "Gate" }]
    }]
  }]
}
```

The JSON types (`IO/PlantDocument.cs`) are separate from the domain model, so the format can evolve without
touching the model, and the model can enforce rules a serializer would not.

### Validation on load

`PlantLoader` rejects, with the JSON path of the problem in the message:

- unknown properties (typos such as `"diamter"` are errors, not silently ignored);
- missing required fields, unknown primitive types, points that are not three finite numbers;
- duplicate element names, and duplicate nozzle names on one item of equipment;
- unsupported pipe sizes;
- a pipe referring to a nozzle that does not exist;
- a pipe whose bore differs from a nozzle it connects to (`… a reducer would be needed`);
- two pipes on one nozzle, or a pipe starting and ending at the same nozzle;
- inverted boxes, zero-length or zero-diameter cylinders, zero nozzle directions;
- units other than millimetres.

Pipes may connect to equipment in other zones, so all equipment is loaded before any pipe.

## Material take-off

`MaterialTakeOff.Calculate` sums, per nominal bore:

| Item | Rule |
|---|---|
| Pipe | Centre-line length, in metres |
| Elbow 90° / 45° | One per bend within 1° of 90° or 45°; any other angle is listed as a special elbow |
| Weld neck flange | Two per pipe, one at each nozzle |
| Gasket | Two per pipe, one per flanged joint |
| Valves | One per valve listed on the pipe, by type |

Centre-line length is the usual first estimate; a detailed take-off subtracts the length taken by fittings.

CSV export always uses `.` as the decimal separator and quotes fields containing commas, so the file reads the same
on any machine, and it is written as UTF-8 with a byte-order mark so Excel shows `°` correctly.
