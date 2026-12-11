# PWManualWeighing – Configuration Parameters

Reference for the configuration parameters of the manual-weighing workflow node
`PWManualWeighing` (see `PWManualWeighing.cs`, static constructor, method
configuration `SMStarting`).

`PWManualWeighing` supports **manual** production: the operator is guided by the
business object `BSOManualWeighing` (plugin of `BSOWorkCenter`), the weighing itself is
executed by the process function `PAFManualWeighing`. Derived classes inherit this
parameter set.

The values are configured per workflow node in the process model (configuration dialog
"Configuration" of the node) and are transferred to the `BSOManualWeighing` dialog,
where some of them can be overwritten by the operator for the current weighing session.

---

## Material / lot selection

### FreeSelectionMode
Type: `bool` (Required), Default: `false`

`true`: the operator can **freely select** the material/quant to be weighed in the
weighing dialog, i.e. the offered quants are not restricted to the current component
position. With `FreeSelectionMode && AutoSelectLot` an automatic lot preassignment also
runs within the free selection.

### AutoSelectLot
Type: `bool` (Required), Default: `false`

`true`: the system **automatically preassigns a lot (FacilityCharge)** to the weighing
(`SetFacilityCharge`), sorted by the priority rule `AutoSelectLotPrio`.
`false`: the operator selects the lot himself.

### AutoSelectLotPrio
Type: `LotUsageEnum` (Optional), Default: `ExpirationFirst`

Priority rule for the automatic lot selection (only relevant with `AutoSelectLot = true`):

| Value | Meaning |
|---|---|
| `FIFO` | Oldest filling date first (`FillingDate` ascending). |
| `ExpirationFirst` | Nearest **expiration date** first (`ExpirationDate` ascending). |
| `LastUsed` | Lot that was used **last** for this material (usage history, `TryGetLastUsedLot`). |
| `LIFO` | Newest filling date first (`FillingDate` descending). |
| `None` | No automatic sorting. |

### IgnoreAutoSelectLot
Type: `bool` (Optional), Default: `false`

"Ignore lot selection if lot quantity is insufficient":
`true` – an automatically preassigned lot is discarded when its stock is smaller than
the remaining demand of the component (`StockQuantityUOM < RemainingDosingQuantityUOM`),
i.e. the next suitable lot is tried / the operator selects.
`false` – the preassigned lot is kept even if its quantity is insufficient.

### EnterLotManually
Type: `bool` (Optional), Default: `false`

`true`: the dialog `BSOManualWeighing` offers the operator the possibility to **enter a
lot manually** (instead of selecting one of the offered quants).

### LotValidation
Type: `LotUsageEnum?` (Optional), Default: `null`

**Validation rule** against which an entered/selected lot is checked
(`ValidateFacilityCharge`):

| Value | Validation behaviour |
|---|---|
| `FIFO` / `LIFO` | The selected quant must be the oldest (`FIFO`) / newest (`LIFO`) quant of the material (`ValidateFacilityChargeFIFOorLIFO`). A deviating selection is rejected. |
| `LastUsed` / `ExpirationFirst` | Currently **without validation logic** (empty branches, see `//TODO Ivan`). |
| `null` / `None` | No validation - any lot may be taken. |

> Note: In contrast to `AutoSelectLotPrio` (selection), `LotValidation` is a
> **check** of the actually used quant.

---

## Component scope / source filter

### ComponentsSeqFrom / ComponentsSeqTo
Type: `Int32` (Optional), Default: `0`

Restricts this node to component positions within a sequence number range
(`ProdOrderPartslistPosRelation.Sequence`) of the batch. `0` = no restriction.
Used to split the components of a recipe between several manual weighing nodes /
work centers.

### IgnoreQuantFromPrevStage
Type: `bool` (Optional), Default: `false`

`true`: quants that were produced in a **previous production stage** (intermediate
products of preceding orders) are not offered as sources. In
`GetAvailableFacilitiesForMaterial` this sets
`posRel.SourceProdOrderPartslistPos.TakeMatFromOtherOrder = true`, so that the silo
search only considers quants of the own recipe order.

### IncludeContainerStores
Type: `bool` (Optional), Default: `false`

`true`: besides the silos (storage bins) also **containers** are offered as weighing
sources. `false`: only `FacilityTypesEnum.StorageBin` sources are offered.

### ReservationMode
Type: `short` (Optional), Default: `0`

Controls the lot-reservation filter of the routing search
(`QrySilosResult.ApplyLotReservationFilter`), analogue to `PWDosing`:

| Value | Meaning |
|---|---|
| `0` (Off) | Strict: only bins that hold the **reserved lots** of the order position are offered. |
| `1` (Reserve) | Bins with reserved lots are sorted **first**, but bins with free stock of the material are still allowed. |

---

## Weighing behaviour

### AutoTare
Type: `bool` (Optional), Default: `false`

`true`: the assigned scale is **tare-weighed automatically** at the start of the
weighing (`ScaleAutoTare`, evaluated by `PAFManualWeighing` when the tare state is still
`None`). `false`: the operator tares himself (command "Tare scale").

### AutoAcknowledge
Type: `bool` (Optional), Default: `false`

`true`: after the target weight has been reached, the weighing is **acknowledged
automatically** (`PAFManualWeighing.WaitForAcknowledge` does not wait for the operator
command "Acknowledge"). `false`: the operator must acknowledge each weighing.

### AutoInterDis
Type: `bool` (Optional), Default: `false`

"Automatic intermediate discharging": if the remaining weighing quantity exceeds the
remaining capacity of the scale/weighing vessel, the node switches automatically to the
sub-state `SMInterDischarging` and the scale is discharged in between
(`interDischargingNeeded && AutoInterDis`). `false`: the operator is asked to confirm
the intermediate discharging.

### DiffWeighing
Type: `bool` (Optional), Default: `false`

"Difference weighing": the dialog shows the **gross weight** (`ShowScaleGross`) and the
posted quantity is calculated as the difference between the current and the initially
weighed-in quantity (quant already in the weighing vessel - `QuantInWeighing`).
`false`: normal weighing, where the scale is taried before each portion.

### EachPosSeparated
Type: `bool` (Optional), Default: `false`

If `true`, each picking line/proportion is weighed **separately in an outer loop**
(intermediate discharging between the positions) instead of weighing all portions one
after the other into the same weighing. Analogue to `PWDosing.EachPosSeparated`.

### ScaleOtherComp
Type: `bool` (Optional), Default: `false`

"Scale remaining components after weighing (batch scaling)": if the operator **aborts**
a weighing (`_IsAborted` / function state `SMAborted`) and the weighed quantity is
`> 0`, the target quantities of the other open components of the **same batch** are
scaled down proportionally with the factor `ActualQuantity / TargetQuantity` of the
aborted component (`DoManualWeighingBooking(..., scaleOtherComp, ...)`).

---

## Rework

### ReworkMaterialNo / ReworkQuantity / CompSequenceNo

With these parameters a **rework (re-grinding/re-conditioning) material** is added
automatically to the recipe, evaluated by `PWManualWeighing_Rework`
(`FindManualWeighingsForRework` = all manual weighing nodes of the group where
`ReworkMaterialNo` is set and `ReworkQuantity > 0`):

| Parameter | Type / Default | Meaning |
|---|---|---|
| `ReworkMaterialNo` | `string`, `""` | Material number of the rework material. If set, the material is inserted as an additional component (position) into the recipe. |
| `ReworkQuantity` | `int` [%], `0` | Quantity of the rework component in **percent of the batch target quantity** (`TargetQuantity * ReworkQuantity / 100`). `0` = no rework component. |
| `CompSequenceNo` | `int`, `0` | Sequence number (`Sequence`) of the inserted rework position in the BOM. If the value is within the `ComponentsSeqFrom/To` range of a weighing node, exactly this node has to weigh the rework component. `0` = next free sequence number. |

---

## Misc

### AutoInsertQuantToStore
Type: `string` (Optional), Default: `""`

**AC-URL of a store (bin)**. If, for the material of a weighing component, **no quant
exists at all** (`GetFacilityChargesForMaterial` returns empty) and this parameter is
set, the node creates a new quant automatically in the given store and books the weighed
quantity inward there (`DoAutoInsertQuantToStore` → `InventoryNewQuant`). This is used
e.g. for direct weigh-ins into packaging without a preceding material issue.
