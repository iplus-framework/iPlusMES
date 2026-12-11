# PWDosing – Configuration Parameters

Reference for the configuration parameters of the dosing workflow node `PWDosing`
(see `PWDosing.cs`, static constructor, method configuration `SMStarting`).
The same parameter set is inherited/overridden by derived workflow classes
(`PWDosingNKG`, `PWManualWeighing`, `PWDosing_Picking`, ...).

The values are configured per workflow node in the process model (configuration dialog
"Configuration" of the node) and can be changed by the operator online for the current
order via the corresponding parameters of the order (parameter transfer).

---

## Component selection

### SkipComponents
Type: `DosingSkipMode` (Required), Default: `False`

Controls what happens when a component **cannot be dosed on this workflow node**
(no route to a suitable silo on the assigned process module), but other dosing
nodes are connected to the same intermediate product:

| Value | Meaning |
|---|---|
| `False` | No skipping. The node waits until the component can be dosed here. |
| `True` | Skip the component, if another workflow node **of the same class** connected to the same intermediate can dose it. |
| `DifferentWFClasses` | Skip the component also, if another workflow node **of a different class** can dose it. |

> Note: Before skipping, the standard checks whether the component could really be dosed
> on the other node (see `#SKIPMALZERS` blocks in `PWDosing_Prod.cs`) and whether blocked
> silos on this scale would later force a source change.

### ComponentsSeqFrom / ComponentsSeqTo
Type: `Int32` (Optional), Default: `0`

Restricts this node to component positions within a sequence number range
(`ProdOrderPartslistPosRelation.Sequence`) of the batch.
`0` = no restriction. Used to split the components of a recipe between several
parallel dosing nodes/weighers (e.g. node A doses components 1-3, node B components 4-6).

### DoseAllPosFromPicking
Type: `bool` (Optional), Default: `false`

Only relevant for dosing from picking orders (commissioning).
`true`: all open picking lines of the picking order are dosed consecutively by this node
(the node iterates over the positions itself). `false`: the node only doses the position
that the workflow/mapping currently provides.

### EachPosSeparated
Type: `bool` (Optional), Default: `false`

If `true`, each picking line/proportion is weighed **separately in an outer loop**
(intermediate discharging between the positions) instead of dosing all portions one
after the other into the same weighing.

---

## Source selection / reservation

### ReservationMode
Type: `short` (Optional), Default: `0`

Controls the lot-reservation filter of the routing search
(`QrySilosResult.ApplyLotReservationFilter`):

| Value | Meaning |
|---|---|
| `0` (Off) | Strict: only silos that hold the **reserved lots** of the order position are offered. |
| `1` (Reserve) | Silos with reserved lots are sorted **first**, but silos with free (non-reserved) stock of the material are still allowed as alternative sources. |

### OldestSilo
Type: `bool` (Optional), Default: `false`

`true`: the source search is restricted to the **oldest** silo
(`SearchMode.OnlyEnabledOldestSilo`) that is enabled and holds reserved/free stock.
Only if this silo is not routable on the assigned scale, alternative sources are considered.

### FacilityNoSort
Type: `string` (Optional), Default: `null`

Priorization order of the silos by facility number (`Facility.FacilityNo`).
Semicolon-separated list of silo numbers. Rules:

- `Silo1;Silo2` – these silos are moved to the **front** of the source list (in this order).
- `!Silo3` – this silo is moved to the **end** of the source list (depriorized).
- Unknown numbers are ignored.

Example: `S1;!S9;S5` – dose preferably from `S1`, then `S5`, `S9` last.

### ManuallyChangeSource
Type: `bool` (Optional), Default: `false`

If `false` (default), the node executes the **automatic source change** in the background
(see operator command "(3) Source/Silo/Cell/Tank is empty => Source change"):
when the remaining stock of the currently dosing silo falls below the zero tolerance
and other silos are available, the dosing of the remaining quantity is restarted
on another source - without user interaction.
If `true`, the silo-empty detection does **not** switch the source automatically,
an alarm is raised and the operator decides (commands (3)/(5)).

### DoseFromFillingSilo
Type: `bool?` (Optional), Default: `null` (tri-state)

Controls whether a silo that is currently being **inward-filled** (active discharging to
this silo) may already be used as dosing source:
`null` = default behaviour of the process module/plant configuration,
`false` = dosing from a filling silo is forbidden,
`true` = explicitly allowed. Evaluated by derived workflow classes
(e.g. `PWCoffeeDosing` in combination with the facility extension `CanDoseFromFillingSilo`).

---

## Quantities / weighing behaviour

### MinDosQuantity
Type: `double` (Optional), Default: `0.0` (falls back to `PAMHopperscale.MinDosingWeight`, then to `0.000001`)

Minimum quantity that must still be dosed, otherwise the (rest-)dosing is skipped:

- **positive value**: if the remaining quantity of a component is smaller than this value
  (in kg), the component is not dosed any more (it is completed with the actual quantity).
- **0**: only quantities greater than zero are dosed.
- **negative value**: "endless dosing" - the component is dosed until the operator aborts
  (`isEndlessDosing`), e.g. for filling to a target weight without fixed batch quantity.

### AdaptToTargetQ
Type: `bool` (Optional), Default: `false`

If `true`, the target quantity of the **next dosing of a component** is adapted to the
total remaining target quantity of the order position: the quantities of already
**completed** dosings of the same component (same batch/intermediate) are summed up
and the remaining dosing weight is recalculated by the relation of target/actual
(`StartNextProdComponent`), so that over- or underdosing of previous batches is compensated.

### ScaleOtherComp
Type: `bool` (Optional), Default: `false`

"Scale remaining components down (batch scaling)":

- If this dosing ends **out of tolerance** (`thisDosingIsInTol != InTol`), the position is
  completed and the target quantities of the other open components of the **same batch**
  are scaled down proportionally with the factor
  `ActualQuantityUOM / TargetQuantityUOM` of this dosing.
- At the empty-silo commands "(2)/(4) Dosing abort > adjust remaining components" the
  scaling of the remaining components is triggered by the operator command itself
  (`OnBookingEmptySource` / `NeedComponentScalingOnEmptySilo`).

### SWTOn
Type: `bool` (Optional), Default: `false`

Activates the **totalizing scale behaviour** (SWT = totalizing weighing): the node uses
the totalized weight (`PAEScaleTotalizing.TotalActualWeight`, `SWTTipWeight`) as actual
quantity instead of the difference weight of the scale. Required for continuous dosing
while the scale is simultaneously emptied/refilled.

### CheckScaleEmpty
Type: `bool` (Optional), Default: `false`

Before starting a dosing, the node checks whether the assigned scale is **empty**
(`PAMHopperscale.IsScaleEmpty`). If the scale is not empty, the error alarm
"Scale is not empty. Dosing couldn't be started!" (`Error50294`) is raised and the
operator has to acknowledge (`EmptyScaleAlarm`) before dosing starts. Protects against
dosing into a scale that still contains material from the previous weighing.

---

## Posting / booking

### BookTargetQIfZero (label "Posting mode")
Type: `PostingMode` (Optional), Default: `False`

Determines which quantity is posted as consumed quantity when the booking is done:

| Value | Meaning |
|---|---|
| `False` | Use the **actual quantity** of the function result (weighed quantity). |
| `UseTargetQuantity` | If the actual quantity is zero, post the **target quantity** instead. |
| `QuantityFromStore` | Ignore the actual quantity and post the **stock difference of the store** (source bin). |

### PrePostQOnDest
Type: `double` (Optional), Default: `0.0`

Pre-posting quantity in kg that is booked at the **start** of the dosing
(`DoPrePostQOnDestBooking`). Used for continuous scales/loss weighings where the target
stock on the destination must already exist during the dosing. At the end the pre-posted
amount is balanced by the real outward booking of the actual quantity (the pre-booking is
identified by its comment `PrePostQOnDest` and adjusted automatically).

---

## Scale-change behaviour

### AutoChangeScale
Type: `double` (Optional), Default: `0.0`

"No waiting for potential scale change if stocks are sufficient [+=kg/-=%]"

If the component is (parallel) dosed on another scale/process module, this node normally
**waits** (20 s-cycle in `StartNextProdComponent`) as long as active dosings are running,
because a scale change to this node could become necessary at the end.

With `AutoChangeScale != 0` the waiting is skipped as soon as **sufficient stock** is
available (`DontWaitForChangeScale = true`):

- **positive value**: absolute reserve in kg that must additionally be available.
- **negative value**: percentage reserve of the remaining target quantity
  (e.g. `-5` = 5 %).

The minimum stock is calculated by `CalcMinStockForScaleChange`:
`minStock = |RemainingDosingWeight| + reserve`
(reserve = kg value, or percentage of target; if the parameter is `0`, the check uses a
default margin of 2 %, but `DontWaitForChangeScale` stays `false`, i.e. the node always
waits until the parallel dosings are finished).
If this stock is not reached, the node keeps waiting and stays available as backup scale.
