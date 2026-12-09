using gip.core.datamodel;
using gip.mes.datamodel;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace gip.mes.facility
{
    /// <summary>
    /// Non-generic base item for calculation of planning material requirements.
    /// Carries the grid-displayable properties (each with [ACPropertyInfo] — the VB
    /// framework only shows decorated properties). The generic subclass keeps the
    /// typed payload for the BL; concrete UI row classes re-expose it as a named,
    /// decorated property the grids can bind.
    /// </summary>
    [ACClassInfo(Const.PackName_VarioManufacturing, "en{'Planning item'}de{'Planungsposition'}", Global.ACKinds.TACSimpleClass, Global.ACStorableTypes.NotStorable, true, false)]
    public class PlanningMRItemBase : INotifyPropertyChanged
    {
        [ACPropertyInfo(999, nameof(ConsumptionDate), ConstApp.TargetDeliveryDate)]
        public DateTime ConsumptionDate { get; set; }

        [ACPropertyInfo(999, nameof(Material), ConstApp.Material)]
        public Material Material { get; set; }

        private bool _Selected;
        /// <summary>Workflow (02.02): true when the material is already selected in the planning.
        /// INPC-backed so a Select-all toggle refreshes every row checkbox.</summary>
        [ACPropertyInfo(999, nameof(Selected), Const.Select)]
        public bool Selected
        {
            get { return _Selected; }
            set
            {
                if (_Selected != value)
                {
                    _Selected = value;
                    OnPropertyChanged(nameof(Selected));
                }
            }
        }

        /// <summary>Workflow (02.02): open OutOrder root positions for this material, any date.</summary>
        [ACPropertyInfo(999, nameof(OpenPosCount), "en{'Open positions'}de{'Offene Positionen'}")]
        public int OpenPosCount { get; set; }

        /// <summary>Workflow (02.02): open OutOrder root positions with delivery date in the planning period.</summary>
        [ACPropertyInfo(999, nameof(OpenPosInPeriodCount), "en{'Open positions in period'}de{'Offene Positionen im Zeitraum'}")]
        public int OpenPosInPeriodCount { get; set; }

        #region INotifyPropertyChanged
        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        #endregion
    }

    /// <summary>
    /// Generic planning item used inside the BL (manager methods keep working unchanged).
    /// NOT bound directly to the UI — the BSO maps these into the concrete row classes below.
    /// </summary>
    public class PlanningMRItem<T> : PlanningMRItemBase
    {
        public T Item { get; set; }
    }

    /// <summary>
    /// Step 2 grid row: selectable material with its current stock (generic Item = stock).
    /// </summary>
    [ACClassInfo(Const.PackName_VarioManufacturing, "en{'Selectable material'}de{'Auswählbares Material'}", Global.ACKinds.TACSimpleClass, Global.ACStorableTypes.NotStorable, true, false)]
    public class PlanningMRItemStockRow : PlanningMRItemBase
    {
        /// <summary>Sum of MaterialStock.StockQuantity (generic Item).</summary>
        [ACPropertyInfo(999, nameof(StockQuantity), ConstApp.StockQuantity)]
        public double StockQuantity { get; set; }

        public static PlanningMRItemStockRow From(PlanningMRItem<double> item)
        {
            return new PlanningMRItemStockRow
            {
                ConsumptionDate = item.ConsumptionDate,
                Material = item.Material,
                Selected = item.Selected,
                OpenPosCount = item.OpenPosCount,
                OpenPosInPeriodCount = item.OpenPosInPeriodCount,
                StockQuantity = item.Item
            };
        }
    }

    /// <summary>
    /// Step 5 / Step 6 grid row: material with the quantity to fulfill (generic Item = quantity).
    /// </summary>
    [ACClassInfo(Const.PackName_VarioManufacturing, "en{'Fulfillment material'}de{'Erfüllungsmaterial'}", Global.ACKinds.TACSimpleClass, Global.ACStorableTypes.NotStorable, true, false)]
    public class PlanningMRItemQuantityRow : PlanningMRItemBase
    {
        /// <summary>Quantity to produce / purchase (generic Item).</summary>
        [ACPropertyInfo(999, nameof(Quantity), ConstApp.TargetQuantity)]
        public double Quantity { get; set; }

        private Partslist _SelectedPartslist;
        /// <summary>Recipe chosen for this row (grid combo column); written to cons.DefaultPartslist on confirm.</summary>
        [ACPropertySelected(999, "Partslist", ConstApp.BOM)]
        public Partslist SelectedPartslist
        {
            get { return _SelectedPartslist; }
            set
            {
                if (_SelectedPartslist == value)
                    return;
                _SelectedPartslist = value;
                OnPropertyChanged(nameof(SelectedPartslist));
            }
        }

        /// <summary>Enabled recipes of this row's material (grid combo list, legacy filter: Material + IsEnabled, version DESC).</summary>
        [ACPropertyList(999, "Partslist", "en{'Recipes'}de{'Rezepturen'}")]
        public List<Partslist> PartslistList { get; set; }

        public static PlanningMRItemQuantityRow From(PlanningMRItem<double> item)
        {
            return new PlanningMRItemQuantityRow
            {
                ConsumptionDate = item.ConsumptionDate,
                Material = item.Material,
                Selected = item.Selected,
                OpenPosCount = item.OpenPosCount,
                OpenPosInPeriodCount = item.OpenPosInPeriodCount,
                Quantity = item.Item
            };
        }
    }

    /// <summary>
    /// Step 4 grid row: open demand for an RB material (generic Item = PlanningMRRequirements).
    /// </summary>
    [ACClassInfo(Const.PackName_VarioManufacturing, "en{'Requirement'}de{'Bedarf'}", Global.ACKinds.TACSimpleClass, Global.ACStorableTypes.NotStorable, true, false)]
    public class PlanningMRItemRequirementsRow : PlanningMRItemBase
    {
        /// <summary>Total required quantity of the demand rows.</summary>
        [ACPropertyInfo(999, nameof(RequiredQuantity), ConstApp.TargetQuantity)]
        public double RequiredQuantity { get; set; }

        /// <summary>Open sales order positions backing the demand.</summary>
        [ACPropertyInfo(999, nameof(OpenOrderPosCount), "en{'Order positions'}de{'Auftragspositionen'}")]
        public int OpenOrderPosCount { get; set; }

        /// <summary>Components of the material's default recipe.</summary>
        [ACPropertyInfo(999, nameof(ComponentCount), "en{'Components'}de{'Komponenten'}")]
        public int ComponentCount { get; set; }

        /// <summary>Original typed payload (kept for the ConfirmRequirements handoff).</summary>
        public PlanningMRRequirements Requirements { get; set; }

        public static PlanningMRItemRequirementsRow From(PlanningMRItem<PlanningMRRequirements> item)
        {
            PlanningMRRequirements req = item.Item;
            int openPos = req?.OutOrderPosList?.Count ?? 0;
            int components = req?.Components?.Count ?? 0;
            double required = 0;
            if (req?.OutOrderPosList != null)
            {
                foreach (OutOrderPos pos in req.OutOrderPosList)
                    required += pos.TargetQuantityUOM;
            }
            return new PlanningMRItemRequirementsRow
            {
                ConsumptionDate = item.ConsumptionDate,
                Material = item.Material,
                Selected = item.Selected,
                OpenPosCount = item.OpenPosCount,
                OpenPosInPeriodCount = item.OpenPosInPeriodCount,
                RequiredQuantity = required,
                OpenOrderPosCount = openPos,
                ComponentCount = components,
                Requirements = req
            };
        }
    }

    /// <summary>
    /// Results tab row: a production order generated by the planning (linked via
    /// PlanningMRProposal). Carries the ProdOrderPartslist for the Show navigation.
    /// </summary>
    [ACClassInfo(Const.PackName_VarioManufacturing, "en{'Generated production order'}de{'Generierter Produktionsauftrag'}", Global.ACKinds.TACSimpleClass, Global.ACStorableTypes.NotStorable, true, false)]
    public class PlanningMRItemProdOrderRow : PlanningMRItemBase
    {
        /// <summary>Production order number (ProdOrder.ProgramNo).</summary>
        [ACPropertyInfo(999, nameof(OrderNo), "en{'Order'}de{'Auftrag'}")]
        public string OrderNo { get; set; }

        /// <summary>Recipe number used by the order (ProdOrderPartslist.Partslist.PartslistNo).</summary>
        [ACPropertyInfo(999, nameof(PartslistNo), "en{'Recipe'}de{'Rezeptur'}")]
        public string PartslistNo { get; set; }

        /// <summary>Target quantity of the order's partslist (ProdOrderPartslist.TargetQuantity).</summary>
        [ACPropertyInfo(999, nameof(TargetQuantity), ConstApp.TargetQuantity)]
        public double TargetQuantity { get; set; }

        /// <summary>Planned start of the order (ProdOrderPartslist.StartDate).</summary>
        [ACPropertyInfo(999, nameof(StartDate), "en{'Start'}de{'Start'}")]
        public DateTime? StartDate { get; set; }

        /// <summary>Production status (ProdOrderPartslist.MDProdOrderState.MDProdOrderStateName).</summary>
        [ACPropertyInfo(999, nameof(StateName), "en{'Status'}de{'Status'}")]
        public string StateName { get; set; }

        /// <summary>The generated partslist (payload for the Show navigation).</summary>
        public ProdOrderPartslist ProdOrderPartslist { get; set; }
    }

    /// <summary>
    /// Results tab row: a purchase order generated by the planning (linked via
    /// PlanningMRProposal). Carries the InOrder for the Show navigation.
    /// </summary>
    [ACClassInfo(Const.PackName_VarioManufacturing, "en{'Generated purchase order'}de{'Generierte Bestellung'}", Global.ACKinds.TACSimpleClass, Global.ACStorableTypes.NotStorable, true, false)]
    public class PlanningMRItemInOrderRow : PlanningMRItemBase
    {
        /// <summary>Purchase order number (InOrder.InOrderNo).</summary>
        [ACPropertyInfo(999, nameof(InOrderNo), "en{'Purchase order'}de{'Bestellung'}")]
        public string InOrderNo { get; set; }

        /// <summary>Distributor company name (InOrder.DistributorCompany.ACCaption).</summary>
        [ACPropertyInfo(999, nameof(Distributor), "en{'Distributor'}de{'Lieferant'}")]
        public string Distributor { get; set; }

        /// <summary>Requested delivery date (InOrder.TargetDeliveryDate).</summary>
        [ACPropertyInfo(999, nameof(TargetDeliveryDate), ConstApp.TargetDeliveryDate)]
        public DateTime? TargetDeliveryDate { get; set; }

        /// <summary>Number of positions in the purchase order.</summary>
        [ACPropertyInfo(999, nameof(PosCount), "en{'Positions'}de{'Positionen'}")]
        public int PosCount { get; set; }

        /// <summary>Sum of the position target quantities (InOrderPos.TargetQuantityUOM).</summary>
        [ACPropertyInfo(999, nameof(TotalQuantity), ConstApp.TargetQuantityUOM)]
        public double TotalQuantity { get; set; }

        /// <summary>Purchase order status (InOrder.MDInOrderState.MDInOrderStateName).</summary>
        [ACPropertyInfo(999, nameof(StateName), "en{'Status'}de{'Status'}")]
        public string StateName { get; set; }

        /// <summary>The generated InOrder (payload for the Show navigation).</summary>
        public InOrder InOrder { get; set; }
    }
}
