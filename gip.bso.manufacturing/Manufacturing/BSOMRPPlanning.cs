// Copyright (c) 2024, gipSoft d.o.o.
// Licensed under the GNU GPLv3 License. See LICENSE file in the project root for full license information.
using gip.core.autocomponent;
using gip.core.datamodel;
using gip.mes.autocomponent;
using gip.mes.datamodel;
using gip.mes.facility;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;

namespace gip.bso.manufacturing
{
    /// <summary>
    /// Businessobject or App for the material requirements planning (MRP).
    /// A planning (PlanningMR) is created for a planning horizon and processed phase by phase in a wizard
    /// (PlanDefinition, MaterialSelection, ConsumptionBased, RequirementBased, FulfillmentProduction, FulfillmentInOrder, Finished).
    /// To search for records, call the Search() method. The database result is copied to the PlanningMRList property.
    /// Select a record in the list (SelectedPlanningMR); the record to be edited is held in CurrentPlanningMR.
    /// Property changes should always be made to CurrentPlanningMR and the Save() method must be called to persist them;
    /// UndoSave() discards the changes, Load() reloads the selected planning from the database.
    /// The New() method creates a new planning with the next number, the name "MRP Planning <date time>" and the range
    /// from PlanningHorizonFrom to PlanningHorizonTo, and saves it immediately. Delete() asks for confirmation
    /// (Question50120) and deletes the current planning with all dependent data in a background worker.
    /// RunMRPCalculation() runs the MRP calculation for the planning horizon (PlanningHorizonFrom/PlanningHorizonTo,
    /// IncludeConsumptionForecast) in a background worker: existing planning data is cleared, demands and supplies are
    /// analyzed, the BOM is exploded, requirements are consolidated and the results are saved.
    /// Edit() switches from the preview layout into the wizard layout and loads the planning data of the current phase.
    /// WizardForward() validates the planning and executes the next phase, WizardBackward() returns to the previous phase;
    /// CancelEdit() discards the wizard changes and returns to the preview layout. With FilterWizardPreviewOnly=true
    /// the phases are only previewed without writing data. When the last phase is finished the layout returns to the preview.
    /// In the MaterialSelection phase the planned materials are managed with AddMaterialToPlanning() and
    /// RemoveMaterialFromPlanning() (PlanningPostionList contains the planned materials, NotPlannedMaterialList the
    /// materials with an MRP procedure which are not planned yet).
    /// In the FulfillmentProduction resp. FulfillmentInOrder phase the fulfillment lists FulfillmentProdOrderPartslistList
    /// resp. FulfillmentInOrderList are loaded; FilterFullfilmentProdOrderPartsList() resp. FilterFullfilmentInOrder()
    /// reload them filtered by the selected materials (PlaningMaterialFilterList) and planning days (PlanningDateFilterList).
    /// ShowOrderDialog() opens the production order of the selected planning position, ShowSalesOrderDialog() its sales order.
    /// ActivatePlanning() asks for confirmation (Question50098) and activates the planning in a background worker:
    /// production orders are created from the planning proposals. RefreshPlanningData() reloads the planning details.
    /// Visit the https://github.com/search?q=org%3Aiplus-framework%20BSOMRPPlanning&amp;type=code on github to read the source code and get a full understanding, or use the github MCP API and search for the class name.
    /// </summary>
    [ACClassInfo(Const.PackName_VarioManufacturing, ConstApp.PlanningMR, Global.ACKinds.TACBSO, Global.ACStorableTypes.NotStorable, true, true, Const.QueryPrefix + PlanningMR.ClassName,
        Description = @"Businessobject or App for the material requirements planning (MRP).
        A planning (PlanningMR) is created for a planning horizon and processed phase by phase in a wizard (PlanDefinition, MaterialSelection, ConsumptionBased, RequirementBased, FulfillmentProduction, FulfillmentInOrder, Finished).
        To search for records, call the Search() method. The database result is copied to the PlanningMRList property.
        Select a record in the list (SelectedPlanningMR); the record to be edited is held in CurrentPlanningMR.
        Property changes should always be made to CurrentPlanningMR and the Save() method must be called to persist them; UndoSave() discards the changes, Load() reloads the selected planning from the database.
        The New() method creates a new planning with the next number, the name ""MRP Planning <date time>"" and the range from PlanningHorizonFrom to PlanningHorizonTo, and saves it immediately. Delete() asks for confirmation (Question50120) and deletes the current planning with all dependent data in a background worker.
        RunMRPCalculation() runs the MRP calculation for the planning horizon (PlanningHorizonFrom/PlanningHorizonTo, IncludeConsumptionForecast) in a background worker: existing planning data is cleared, demands and supplies are analyzed, the BOM is exploded, requirements are consolidated and the results are saved.
        Edit() switches from the preview layout into the wizard layout and loads the planning data of the current phase.
        WizardForward() validates the planning and executes the next phase, WizardBackward() returns to the previous phase; CancelEdit() discards the wizard changes and returns to the preview layout. With FilterWizardPreviewOnly=true the phases are only previewed without writing data. When the last phase is finished the layout returns to the preview.
        In the MaterialSelection phase the planned materials are managed with AddMaterialToPlanning() and RemoveMaterialFromPlanning() (PlanningPostionList contains the planned materials, NotPlannedMaterialList the materials with an MRP procedure which are not planned yet).
        In the FulfillmentProduction resp. FulfillmentInOrder phase the fulfillment lists FulfillmentProdOrderPartslistList resp. FulfillmentInOrderList are loaded; FilterFullfilmentProdOrderPartsList() resp. FilterFullfilmentInOrder() reload them filtered by the selected materials (PlaningMaterialFilterList) and planning days (PlanningDateFilterList).
        ShowOrderDialog() opens the production order of the selected planning position, ShowSalesOrderDialog() its sales order.
        ActivatePlanning() asks for confirmation (Question50098) and activates the planning in a background worker: production orders are created from the planning proposals. RefreshPlanningData() reloads the planning details.
        Visit the https://github.com/search?q=org%3Aiplus-framework%20BSOMRPPlanning&type=code on github to read the source code and get a full understanding, or use the github MCP API and search for the class name.
        ")]
    public partial class BSOMRPPlanning : ACBSOvbNav
    {
        #region const

        public const string BGWorkerMethod_RunMRP = @"RunMRP";
        public const string BGWorkerMethod_ActivatePlanning = @"ActivatePlanning";
        public const string BGWorkerMethod_DeletePlanning = @"DeletePlanning";
        public const string CONST_WizardPlan = @"Wizard";

        #endregion

        #region c'tors

        public BSOMRPPlanning(gip.core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
            : base(acType, content, parentACObject, parameter, acIdentifier)
        {
        }

        public override bool ACInit(Global.ACStartTypes startChildMode = Global.ACStartTypes.Automatic)
        {
            if (!base.ACInit(startChildMode))
                return false;
            // suggested period: Monday-Sunday of the current week (same convention as the test-data generator)
            DateTime today = DateTime.Now.Date;
            int daysSinceMonday = ((int)today.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
            _PlanningHorizonFrom = today.AddDays(-daysSinceMonday);
            _PlanningHorizonTo = _PlanningHorizonFrom.AddDays(6);

            _ProdOrderManager = ACProdOrderManager.ACRefToServiceInstance(this);
            if (_ProdOrderManager == null)
                throw new Exception("ProdOrderManager not configured");

            _PlanningMRManager = MRPPlanningManager.ACRefToServiceInstance(this);
            if (_ProdOrderManager == null)
                throw new Exception("PlanningMRManager not configured");

            CurrentLayoutEnum = MRPPlanningLayoutEnum.Preview;

            Search();

            return true;
        }

        public override async Task<bool> ACDeInit(bool deleteACClassTask = false)
        {
            if (_ProdOrderManager != null)
            {
                ACProdOrderManager.DetachACRefFromServiceInstance(this, _ProdOrderManager);
            }
            _ProdOrderManager = null;

            if (_PlanningMRManager != null)
            {
                MRPPlanningManager.DetachACRefFromServiceInstance(this, _PlanningMRManager);
            }
            _PlanningMRManager = null;
            _AccessPrimary.NavSearchExecuting -= _AccessPrimary_NavSearchExecuting;

            return await base.ACDeInit(deleteACClassTask);
        }
        #endregion

        #region Managers

        protected ACRef<ACProdOrderManager> _ProdOrderManager = null;
        public ACProdOrderManager ProdOrderManager
        {
            get
            {
                if (_ProdOrderManager == null)
                    return null;
                return _ProdOrderManager.ValueT;
            }
        }

        protected ACRef<MRPPlanningManager> _PlanningMRManager = null;
        public MRPPlanningManager PlanningMRManager
        {
            get
            {
                if (_PlanningMRManager == null)
                    return null;
                return _PlanningMRManager.ValueT;
            }
        }


        #endregion

        #region Properties

        #region Properties -> Layouts

        private MRPPlanningLayoutEnum _CurrentLayoutEnum;
        public MRPPlanningLayoutEnum CurrentLayoutEnum
        {
            get
            {
                return _CurrentLayoutEnum;
            }
            set
            {
                _CurrentLayoutEnum = value;
                CurrentLayout = GetLayout(value.ToString());
            }
        }


        /// <summary>
        /// Source Property: 
        /// </summary>
        private string _CurrentLayout;
        [ACPropertyInfo(999, nameof(CurrentLayout), "en{'Current layout'}de{'Aktuelles Layout'}", Description = "Name of the currently displayed layout: Preview (list of plannings) or Wizard (phase dialog). Set via CurrentLayoutEnum.")]
        public string CurrentLayout
        {
            get
            {
                return _CurrentLayout;
            }
            set
            {
                if (_CurrentLayout != value)
                {
                    _CurrentLayout = value;
                    OnPropertyChanged();
                }
            }
        }

        private MRPPlanningPhaseEnum _WizardLayoutEnum;
        public MRPPlanningPhaseEnum WizardLayoutEnum
        {
            get
            {
                return _WizardLayoutEnum;
            }
            set
            {
                _WizardLayoutEnum = value;
                WizardLayout = GetLayout(CONST_WizardPlan + value.ToString());
            }
        }

        /// <summary>
        /// Source Property: 
        /// </summary>
        private string _WizardLayout;
        [ACPropertyInfo(999, nameof(WizardLayout), "en{'Wizard layout'}de{'Wizard-Layout'}", Description = "Name of the currently displayed wizard phase layout. Set via WizardLayoutEnum.")]
        public string WizardLayout
        {
            get
            {
                return _WizardLayout;
            }
            set
            {
                if (_WizardLayout != value)
                {
                    _WizardLayout = value;
                    OnPropertyChanged();
                }
            }
        }

        #region Properties -> Layouts->PlanningPhase
        public const string PlanningPhase = "PlanningPhase";
        private ACValueItem _SelectedPlanningPhase;
        /// <summary>
        /// Selected property for ACValueItem
        /// </summary>
        /// <value>The selected PlanningPhase</value>
        [ACPropertySelected(9999, nameof(PlanningPhase), "en{'Viewed phase'}de{'Angesehene Phase'}", Description = "Planning phase currently viewed in the wizard; WizardBackward() returns to the phase selected here.")]
        public ACValueItem SelectedPlanningPhase
        {
            get
            {
                return _SelectedPlanningPhase;
            }
            set
            {
                if (_SelectedPlanningPhase != value)
                {
                    _SelectedPlanningPhase = value;
                    OnPropertyChanged();
                }
            }
        }


        private List<ACValueItem> _PlanningPhaseList;
        /// <summary>
        /// List property for ACValueItem
        /// </summary>
        /// <value>The PlanningPhase list</value>
        [ACPropertyList(9999, nameof(PlanningPhase), Description = "List of all MRP planning phases (MRPPlanningPhaseList) selectable in the wizard.")]
        public List<ACValueItem> PlanningPhaseList
        {
            get
            {
                if (_PlanningPhaseList == null)
                {
                    _PlanningPhaseList = DatabaseApp.MRPPlanningPhaseList.ToList();
                }
                return _PlanningPhaseList;
            }
        }

        #endregion


        #endregion

        #region Properties -> ACAccessNav (PlanningMR)
        public override IAccessNav AccessNav { get { return AccessPrimary; } }

        ACAccessNav<PlanningMR> _AccessPrimary;
        [ACPropertyAccessPrimary(9999, PlanningMR.ClassName, Description = "Navigation access to the PlanningMR records; SearchWord filters on the planning number, sorted by planning number descending. Templates are excluded.")]
        public ACAccessNav<PlanningMR> AccessPrimary
        {
            get
            {
                if (_AccessPrimary == null && ACType != null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQueryByClass(null, PrimaryNavigationquery(), ACType.ACIdentifier);
                    if (navACQueryDefinition != null)
                    {
                        navACQueryDefinition.CheckAndReplaceColumnsIfDifferent(NavigationqueryDefaultFilter, NavigationqueryDefaultSort);
                    }
                    _AccessPrimary = navACQueryDefinition.NewAccessNav<PlanningMR>(PlanningMR.ClassName, this);
                    _AccessPrimary.NavSearchExecuting += _AccessPrimary_NavSearchExecuting;

                }
                return _AccessPrimary;
            }
        }

        private IQueryable<PlanningMR> _AccessPrimary_NavSearchExecuting(IQueryable<PlanningMR> result)
        {
            return result;
        }

        protected virtual List<ACFilterItem> NavigationqueryDefaultFilter
        {
            get
            {
                List<ACFilterItem> aCFilterItems = new List<ACFilterItem>();

                ACFilterItem filterNotTemplate = new ACFilterItem(Global.FilterTypes.filter, nameof(PlanningMR.Template), Global.LogicalOperators.equal, Global.Operators.and, "False", true, true);
                aCFilterItems.Add(filterNotTemplate);

                ACFilterItem filterPlanningMRNo = new ACFilterItem(Global.FilterTypes.filter, nameof(PlanningMR.PlanningMRNo), Global.LogicalOperators.contains, Global.Operators.or, null, true, true);
                aCFilterItems.Add(filterPlanningMRNo);

                return aCFilterItems;
            }
        }

        protected virtual List<ACSortItem> NavigationqueryDefaultSort
        {
            get
            {
                return new List<ACSortItem>()
                {
                    new ACSortItem(nameof(PlanningMR.PlanningMRNo), Global.SortDirections.descending, true)
                };
            }
        }

        [ACPropertySelected(9999, PlanningMR.ClassName, Description = "Selected planning in the navigation list.")]
        public PlanningMR SelectedPlanningMR
        {
            get
            {
                if (AccessPrimary == null)
                    return null;
                return AccessPrimary.Selected;
            }
            set
            {
                if (AccessPrimary == null)
                    return;
                if (AccessPrimary.Selected != value)
                {
                    AccessPrimary.Selected = value;
                    OnPropertyChanged();
                    LoadPlanningDetails();
                    // Finished plans open their results view (timeline / generated ProdOrders / InOrders
                    // tabs) immediately — no wizard start needed. Active plans keep the explicit start.
                    if (value != null
                        && value.PlanningMRPhaseIndex >= (short)MRPPlanningPhaseEnum.Finished
                        && WizardPhase == MRPPlanningPhaseEnum.None)
                    {
                        WizardPhase = MRPPlanningPhaseEnum.Finished;
                        ResetWorkflowLists();
                    }
                }
            }
        }

        [ACPropertyCurrent(9999, PlanningMR.ClassName, Description = "Current planning which is displayed and edited. Property changes are made here and persisted with Save().")]
        public PlanningMR CurrentPlanningMR
        {
            get
            {
                if (AccessPrimary == null)
                    return null;
                return AccessPrimary.Current;
            }
            set
            {
                if (AccessPrimary == null)
                    return;
                if (AccessPrimary.Current != value)
                {
                    AccessPrimary.Current = value;
                    OnPropertyChanged("CurrentPlanningMR");
                }
            }
        }


        [ACPropertyList(9999, PlanningMR.ClassName, Description = "Result list of Search(): all plannings (except templates) sorted by planning number descending.")]
        public IEnumerable<PlanningMR> PlanningMRList
        {
            get
            {
                if (AccessPrimary == null)
                    return null;
                return AccessPrimary.NavList;
            }
        }

        #endregion

        #region Properties -> Filter

        private DateTime _PlanningHorizonFrom;
        [ACPropertySelected(998, "PlanningHorizonFrom", "en{'Planning Horizon From'}de{'Planungshorizont Von'}", Description = "Start of the planning horizon. New plannings and RunMRPCalculation() use this date as RangeFrom.")]
        public DateTime PlanningHorizonFrom
        {
            get { return _PlanningHorizonFrom; }
            set
            {
                if (_PlanningHorizonFrom != value)
                {
                    _PlanningHorizonFrom = value;
                    OnPropertyChanged("PlanningHorizonFrom");
                }
            }
        }

        private DateTime _PlanningHorizonTo;
        [ACPropertySelected(997, "PlanningHorizonTo", "en{'Planning Horizon To'}de{'Planungshorizont Bis'}", Description = "End of the planning horizon. New plannings and RunMRPCalculation() use this date as RangeTo. Must be after PlanningHorizonFrom.")]
        public DateTime PlanningHorizonTo
        {
            get { return _PlanningHorizonTo; }
            set
            {
                if (_PlanningHorizonTo != value)
                {
                    _PlanningHorizonTo = value;
                    OnPropertyChanged("PlanningHorizonTo");
                }
            }
        }

        private bool _IncludeConsumptionForecast = true;
        [ACPropertySelected(996, "IncludeConsumptionForecast", "en{'Include Consumption Forecast'}de{'Verbrauchsprognose einbeziehen'}", Description = "If true, consumption forecasts are included in the MRP calculation.")]
        public bool IncludeConsumptionForecast
        {
            get { return _IncludeConsumptionForecast; }
            set
            {
                if (_IncludeConsumptionForecast != value)
                {
                    _IncludeConsumptionForecast = value;
                    OnPropertyChanged("IncludeConsumptionForecast");
                }
            }
        }

        /// <summary>
        /// Source Property: 
        /// </summary>
        private bool _FilterWizardPreviewOnly;
        [ACPropertyInfo(999, nameof(FilterWizardPreviewOnly), "en{'Preview Only'}de{'Nur Vorschau'}", Description = "If true, the wizard phases are only previewed without writing data and WizardForward() does not persist the phase change.")]
        public bool FilterWizardPreviewOnly
        {
            get
            {
                return _FilterWizardPreviewOnly;
            }
            set
            {
                if (_FilterWizardPreviewOnly != value)
                {
                    _FilterWizardPreviewOnly = value;
                    OnPropertyChanged();
                }
            }
        }

        #region Properties -> Filter -> PlaningMaterialFilter
        #region PlaningMaterialFilter
        private Material _SelectedPlaningMaterialFilter;
        /// <summary>
        /// Selected property for Material
        /// </summary>
        /// <value>The selected PlaningMaterialFilter</value>
        [ACPropertySelected(9999, "PropertyGroupName", "en{'Material filter'}de{'Materialfilter'}", Description = "Selected material of the material filter list (PlaningMaterialFilter) used by the fulfillment filters.")]
        public Material SelectedPlaningMaterialFilter
        {
            get
            {
                return _SelectedPlaningMaterialFilter;
            }
            set
            {
                if (_SelectedPlaningMaterialFilter != value)
                {
                    _SelectedPlaningMaterialFilter = value;
                    OnPropertyChanged(nameof(SelectedPlaningMaterialFilter));
                }
            }
        }


        private List<Material> _PlaningMaterialFilterList;
        /// <summary>
        /// List property for Material
        /// </summary>
        /// <value>The PlaningMaterialFilter list</value>
        [ACPropertyList(9999, "PropertyGroupName", Description = "Materials of the current planning with selection flag (PlaningMaterialFilter), used to filter the fulfillment lists.")]
        public List<Material> PlaningMaterialFilterList
        {
            get
            {
                if (_PlaningMaterialFilterList == null)
                    _PlaningMaterialFilterList = new List<Material>();
                return _PlaningMaterialFilterList;
            }
        }

        private List<Material> LoadPlaningMaterialFilterList(PlanningMR planningMR)
        {
            return
                planningMR
                .PlanningMRCons_PlanningMR
                .Select(c => c.Material)
                .OrderBy(c => c.MaterialNo)
                .Distinct()
                .ToList();
        }
        #endregion


        #endregion

        #region Properties -> Filter -> PlanningDateFilter
        public const string PlanningDateFilter = "PlanningDateFilter";
        private ACValueItem _SelectedPlanningDateFilter;
        /// <summary>
        /// Selected property for ACValueItem
        /// </summary>
        /// <value>The selected PlanningDateFilter</value>
        [ACPropertySelected(9999, nameof(PlanningDateFilter), "en{'Planning day'}de{'Planungstag'}", Description = "Selected planning day used to filter the fulfillment lists; '-' means all days of the planning range.")]
        public ACValueItem SelectedPlanningDateFilter
        {
            get
            {
                return _SelectedPlanningDateFilter;
            }
            set
            {
                if (_SelectedPlanningDateFilter != value)
                {
                    _SelectedPlanningDateFilter = value;
                    OnPropertyChanged();
                }
            }
        }


        private List<ACValueItem> _PlanningDateFilterList;
        /// <summary>
        /// List property for ACValueItem
        /// </summary>
        /// <value>The PlanningDateFilter list</value>
        [ACPropertyList(9999, nameof(PlanningDateFilter), Description = "List of planning days of the current planning range ('-' for all days) with selection flag.")]
        public List<ACValueItem> PlanningDateFilterList
        {
            get
            {
                if (_PlanningDateFilterList == null)
                    _PlanningDateFilterList = new List<ACValueItem>();
                return _PlanningDateFilterList;
            }
            set
            {
                _PlanningDateFilterList = value;
                OnPropertyChanged();
            }
        }

        public List<ACValueItem> GetPlanningDateFilterList(DateTime from, DateTime to)
        {
            List<ACValueItem> list = new List<ACValueItem>();
            if (CurrentPlanningMR != null && CurrentPlanningMR.RangeFrom.HasValue && CurrentPlanningMR.RangeTo.HasValue)
            {
                ACValueItem allItem = new ACValueItem("-", null, null);
                list.Add(allItem);
                for (DateTime date = from; date <= to; date = date.AddDays(1))
                {
                    ACValueItem item = new ACValueItem(date.ToString("dd.MM.yyyy"), date, null);
                    list.Add(item);
                }
            }
            return list;
        }

        #endregion

        #endregion

        #region Properties -> PlanningPostion (PlanningMRPos)

        public const string PlanningPostion = "PlanningPostion";

        private ConsumptionModel _SelectedPlanningPostion;
        /// <summary>
        /// Selected property for ConsumptionModel
        /// </summary>
        /// <value>The selected PlanningPostion</value>
        [ACPropertySelected(9999, nameof(PlanningPostion), "en{'Planning position'}de{'Planungsposition'}", Description = "Selected planning position (material consumption of the planning) with its components and fulfillment data.")]
        public ConsumptionModel SelectedPlanningPostion
        {
            get
            {
                return _SelectedPlanningPostion;
            }
            set
            {
                if (_SelectedPlanningPostion != value)
                {
                    _SelectedPlanningPostion = value;
                    OnPropertyChanged(nameof(SelectedPlanningPostion));
                }
            }
        }


        private List<ConsumptionModel> _PlanningPostionList;
        /// <summary>
        /// List property for ConsumptionModel
        /// </summary>
        /// <value>The PlanningPostion list</value>
        [ACPropertyList(9999, nameof(PlanningPostion), Description = "Planning positions (material consumptions) of the current planning phase, sorted by material number.")]
        public List<ConsumptionModel> PlanningPostionList
        {
            get
            {
                if (_PlanningPostionList == null)
                    _PlanningPostionList = new List<ConsumptionModel>();
                return _PlanningPostionList;
            }
            set
            {
                _PlanningPostionList = value;
                OnPropertyChanged();
            }
        }


        #endregion

        #region Properties -> NotPlannedMaterial

        public const string NotPlannedMaterial = "NotPlannedMaterial";
        private Material _SelectedNotPlannedMaterial;
        /// <summary>
        /// Selected property for Material
        /// </summary>
        /// <value>The selected NotPlannedMaterial</value>
        [ACPropertySelected(9999, nameof(NotPlannedMaterial), "en{'not planned material'}de{'nicht geplantes Material'}", Description = "Selected material of the list of materials with MRP procedure which are not planned yet (MaterialSelection phase).")]
        public Material SelectedNotPlannedMaterial
        {
            get
            {
                return _SelectedNotPlannedMaterial;
            }
            set
            {
                if (_SelectedNotPlannedMaterial != value)
                {
                    _SelectedNotPlannedMaterial = value;
                    OnPropertyChanged(nameof(SelectedNotPlannedMaterial));
                }
            }
        }


        private List<Material> _NotPlannedMaterialList;
        /// <summary>
        /// List property for Material
        /// </summary>
        /// <value>The NotPlannedMaterial list</value>
        [ACPropertyList(9999, nameof(NotPlannedMaterial), Description = "Materials with an MRP procedure which are not contained in the current planning (MaterialSelection phase).")]
        public List<Material> NotPlannedMaterialList
        {
            get
            {
                if (_NotPlannedMaterialList == null)
                {
                    _NotPlannedMaterialList = new List<Material>();
                }
                return _NotPlannedMaterialList;
            }
            set
            {
                _NotPlannedMaterialList = value;
                OnPropertyChanged(nameof(NotPlannedMaterialList));
            }
        }

        #endregion

        #region Properties -> FulfillmentInOrder

        public const string FulfillmentInOrder = "FulfillmentInOrder";

        private ConsumptionModel _SelectedFulfillmentInOrder;
        /// <summary>
        /// Selected property for ConsumptionModel
        /// </summary>
        /// <value>The selected FulfillmentInOrder</value>
        [ACPropertySelected(9999, nameof(FulfillmentInOrder), "en{'Fulfillment in order'}de{'Abdeckung im Auftrag'}", Description = "Selected fulfillment row: how a material requirement is covered by an existing sales order position.")]
        public ConsumptionModel SelectedFulfillmentInOrder
        {
            get
            {
                return _SelectedFulfillmentInOrder;
            }
            set
            {
                if (_SelectedFulfillmentInOrder != value)
                {
                    _SelectedFulfillmentInOrder = value;
                    OnPropertyChanged(nameof(SelectedFulfillmentInOrder));
                }
            }
        }


        private List<ConsumptionModel> _FulfillmentInOrderList;
        /// <summary>
        /// List property for ConsumptionModel
        /// </summary>
        /// <value>The FulfillmentInOrder list</value>
        [ACPropertyList(9999, nameof(FulfillmentInOrder), Description = "Fulfillment rows of the FulfillmentInOrder phase: requirements covered by sales order positions, filterable by material and planning day.")]
        public List<ConsumptionModel> FulfillmentInOrderList
        {
            get
            {
                if (_FulfillmentInOrderList == null)
                    _FulfillmentInOrderList = new List<ConsumptionModel>();
                return _FulfillmentInOrderList;
            }
            set
            {
                _FulfillmentInOrderList = value;
                OnPropertyChanged();
            }
        }


        #endregion

        #region  Properties -> FulfillmentProdOrderPartslist
        public const string FulfillmentProdOrderPartslist = "FulfillmentProdOrderPartslist";
        private ConsumptionModel _SelectedFulfillmentProdOrderPartslist;
        /// <summary>
        /// Selected property for ConsumptionModel
        /// </summary>
        /// <value>The selected FulfillmentProdOrderPartslist</value>
        [ACPropertySelected(9999, nameof(FulfillmentProdOrderPartslist), "en{'Fulfillment in production'}de{'Abdeckung in Produktion'}", Description = "Selected fulfillment row: how a material requirement is covered by an existing production order.")]
        public ConsumptionModel SelectedFulfillmentProdOrderPartslist
        {
            get
            {
                return _SelectedFulfillmentProdOrderPartslist;
            }
            set
            {
                if (_SelectedFulfillmentProdOrderPartslist != value)
                {
                    _SelectedFulfillmentProdOrderPartslist = value;
                    OnPropertyChanged();
                }
            }
        }


        private List<ConsumptionModel> _FulfillmentProdOrderPartslistList;
        /// <summary>
        /// List property for ConsumptionModel
        /// </summary>
        /// <value>The FulfillmentProdOrderPartslist list</value>
        [ACPropertyList(9999, nameof(FulfillmentProdOrderPartslist), Description = "Fulfillment rows of the FulfillmentProduction phase: requirements covered by production orders, filterable by material and planning day.")]
        public List<ConsumptionModel> FulfillmentProdOrderPartslistList
        {
            get
            {
                if (_FulfillmentProdOrderPartslistList == null)
                    _FulfillmentProdOrderPartslistList = new List<ConsumptionModel>();
                return _FulfillmentProdOrderPartslistList;
            }
            set
            {
                _FulfillmentProdOrderPartslistList = value;
                OnPropertyChanged(nameof(FulfillmentProdOrderPartslistList));
            }
        }

        #endregion

        #endregion

        #region BSO->ACMethod

        #region BSO->ACMethod->Standard

        [ACMethodCommand(PlanningMR.ClassName, "en{'Save'}de{'Speichern'}", (short)MISort.Save, false, Global.ACKinds.MSMethodPrePost, Description = "Saves the changes made on CurrentPlanningMR to the database.")]
        public void Save()
        {
            OnSave();
        }

        public bool IsEnabledSave()
        {
            return OnIsEnabledSave();
        }

        [ACMethodCommand(PlanningMR.ClassName, "en{'Undo'}de{'Nicht speichern'}", (short)MISort.UndoSave, false, Global.ACKinds.MSMethodPrePost, Description = "Discards the unsaved changes on CurrentPlanningMR.")]
        public void UndoSave()
        {
            OnUndoSave();
        }

        public bool IsEnabledUndoSave()
        {
            return OnIsEnabledUndoSave();
        }

        [ACMethodInteraction(PlanningMR.ClassName, "en{'Load'}de{'Laden'}", (short)MISort.Load, false, "SelectedPlanningMR", Global.ACKinds.MSMethodPrePost, Description = "Reloads the selected planning with fresh database data if another user has changed it in the background.")]
        public void Load(bool requery = false)
        {
            if (!PreExecute("Load"))
                return;
            LoadEntity<PlanningMR>(requery, () => SelectedPlanningMR, () => CurrentPlanningMR, c => CurrentPlanningMR = c,
                        DatabaseApp
                        .PlanningMR
                        .Where(c => c.PlanningMRID == SelectedPlanningMR.PlanningMRID));
            PostExecute("Load");
        }

        public bool IsEnabledLoad()
        {
            return SelectedPlanningMR != null;
        }

        [ACMethodCommand(PlanningMR.ClassName, ConstApp.Search, (short)MISort.Search, Description = "Searches the plannings (except templates) and fills the PlanningMRList property, sorted by planning number descending.")]
        public void Search()
        {
            if (AccessPrimary == null)
                return;
            AccessPrimary.NavSearch(DatabaseApp);
            OnPropertyChanged(nameof(PlanningMRList));
        }

        #endregion

        #region BSO->ACMethod->PlanningMR new / delete

        [ACMethodInteraction(PlanningMR.ClassName, Const.New, (short)MISort.New, true, nameof(SelectedPlanningMR), Global.ACKinds.MSMethodPrePost, Description = "Creates a new planning with the next planning number, the name 'MRP Planning <date time>' and the range from PlanningHorizonFrom to PlanningHorizonTo, and saves it immediately.")]
        public void New()
        {
            string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(PlanningMR), PlanningMR.NoColumnName, PlanningMR.FormatNewNo, this);
            PlanningMR planningMR = PlanningMR.NewACObject(DatabaseApp, null, secondaryKey);
            planningMR.PlanningName = $"MRP Planning {DateTime.Now:yyyy-MM-dd HH:mm}";
            planningMR.RangeFrom = PlanningHorizonFrom;
            planningMR.RangeTo = PlanningHorizonTo;

            AccessPrimary.NavList.Add(planningMR);
            DatabaseApp.PlanningMR.Add(planningMR);
            CurrentPlanningMR = planningMR;
            SelectedPlanningMR = planningMR;
            ACSaveChanges();
            OnPropertyChanged(nameof(PlanningMRList));
        }

        public bool IsEnabledNew()
        {
            return true;
        }

        [ACMethodInteraction(PlanningMR.ClassName, ConstApp.Delete, (short)MISort.Delete, true, nameof(CurrentPlanningMR), Global.ACKinds.MSMethodPrePost, Description = "Asks for confirmation (Question50120) and deletes the current planning with all dependent data in a background worker, then refreshes the list.")]
        public async void Delete()
        {
            if (AccessPrimary == null || CurrentPlanningMR == null)
                return;

            Global.MsgResult result = await Messages.QuestionAsync(this, "Question50120", Global.MsgResult.Yes, false, CurrentPlanningMR.PlanningMRNo);
            if (result == Global.MsgResult.Yes)
            {
                BackgroundWorker.RunWorkerAsync(BGWorkerMethod_DeletePlanning);
                await ShowDialogAsync(this, DesignNameProgressBar);
            }
        }

        public bool IsEnabledDelete()
        {
            return CurrentPlanningMR != null;
        }

        #endregion

        #region BSO->ACMethod->Wizard

        #region BSO->ACMethod->Wizard-> Forward / Backward | Edit


        /// <summary>
        /// Source Property: Edit
        /// </summary>
        [ACMethodInfo(nameof(Edit), "en{'Edit'}de{'Bearbeiten'}", 999, Description = "Switches from the preview layout into the wizard layout, selects the current phase of the planning and loads its planning data.")]
        public async Task Edit()
        {
            if (!IsEnabledEdit())
                return;
            SetSelectedPlanningPhase(CurrentPlanningMR.MRPPlanningPhase);
            BackgroundWorker.RunWorkerAsync(nameof(DoLoadMRPData));
            await ShowDialogAsync(this, DesignNameProgressBar);
        }

        public bool IsEnabledEdit()
        {
            return
                SelectedPlanningMR != null
                && SelectedPlanningMR.PlanningMRPhaseIndex < (short)MRPPlanningPhaseEnum.Finished
                && CurrentLayoutEnum == MRPPlanningLayoutEnum.Preview;
        }

        /// <summary>
        /// Source Property: Edit
        /// </summary>
        [ACMethodInfo("Edit", Const.Cancel, 999, Description = "Discards the wizard changes (ACUndoChanges) and returns to the preview layout.")]
        public void CancelEdit()
        {
            if (!IsEnabledCancelEdit())
                return;


            DatabaseApp.ACUndoChanges();
            LoadPreview();
            CurrentLayoutEnum = MRPPlanningLayoutEnum.Preview;
        }

        private void LoadPreview()
        {

        }

        public bool IsEnabledCancelEdit()
        {
            return CurrentLayout != MRPPlanningLayoutEnum.Preview.ToString();
        }


        /// <summary>
        /// Source Property: WizardForward
        /// </summary>
        [ACMethodInfo(nameof(WizardForward), ConstApp.Forward, 999, Description = "Validates the planning (PlanningMRManager.Validate) and executes the next planning phase in a background worker; on validation errors the messages are shown instead.")]
        public async Task WizardForward()
        {
            if (!IsEnabledWizardForward())
                return;

            MsgWithDetails validateMsg = PlanningMRManager.Validate(CurrentPlanningMR);

            if (validateMsg.IsSucceded())
            {
                BackgroundWorker.RunWorkerAsync(nameof(DoPlanningForward));
                await ShowDialogAsync(this, DesignNameProgressBar);
            }
            else
            {
                await Messages.MsgAsync(validateMsg);
            }
        }

        public bool IsEnabledWizardForward()
        {
            return
                CurrentPlanningMR != null
                && CurrentPlanningMR.PlanningMRPhaseIndex < (short)MRPPlanningPhaseEnum.Finished
                && (!FilterWizardPreviewOnly || ((MRPPlanningPhaseEnum)SelectedPlanningPhase.Value) < CurrentPlanningMR.MRPPlanningPhase)
                && CurrentLayoutEnum != MRPPlanningLayoutEnum.Preview;
        }

        /// <summary>
        /// Source Property: WizardForward
        /// </summary>
        [ACMethodInfo(nameof(WizardBackward), ConstApp.Backward, 999, Description = "Returns to the previous planning phase (or the phase selected in SelectedPlanningPhase) and reloads its data.")]
        public async Task WizardBackward()
        {
            if (!IsEnabledWizardBackward())
                return;

            BackgroundWorker.RunWorkerAsync(nameof(DoPlanningBackward));
            await ShowDialogAsync(this, DesignNameProgressBar);
        }

        public bool IsEnabledWizardBackward()
        {
            return
                CurrentPlanningMR != null
                && CurrentPlanningMR.MRPPlanningPhase > (short)MRPPlanningPhaseEnum.PlanDefinition
                && CurrentLayoutEnum != MRPPlanningLayoutEnum.Preview;
        }

        #endregion

        #region BSO->ACMethod->Wizard -> NotPlannedMaterial

        [ACMethodInfo(nameof(RemoveMaterialFromPlanning), ConstApp.Delete, 999, Description = "Removes the selected planning position (material) from the planning and moves the material back to the NotPlannedMaterialList. Only enabled in the MaterialSelection phase.")]
        public void RemoveMaterialFromPlanning()
        {
            if (!IsEnabledRemoveMaterialFromPlanning())
                return;
            ConsumptionModel consumptionModel = SelectedPlanningPostion;
            Material material = consumptionModel.PlanningMRCons.Material;
            PlanningMRManager.DeleteConsumption(DatabaseApp, consumptionModel);
            PlanningPostionList.Remove(consumptionModel);
            OnPropertyChanged(nameof(PlanningPostionList));
            SelectedPlanningPostion = PlanningPostionList.FirstOrDefault();

            NotPlannedMaterialList.Add(material);
            NotPlannedMaterialList = NotPlannedMaterialList.OrderBy(m => m.MaterialNo).ToList();
            SelectedNotPlannedMaterial = material;
        }

        public bool IsEnabledRemoveMaterialFromPlanning()
        {
            return
                SelectedPlanningPostion != null
                && CurrentPlanningMR != null
                && CurrentPlanningMR.PlanningMRPhaseIndex == (short)MRPPlanningPhaseEnum.MaterialSelection;
        }

        [ACMethodInfo(nameof(AddMaterialToPlanning), ConstApp.Add, 999, Description = "Adds the material selected in NotPlannedMaterialList to the planning as a new planning position. Only enabled in the MaterialSelection phase.")]
        public void AddMaterialToPlanning(Material material)
        {
            if (!IsEnabledAddMaterialToPlanning())
                return;

            ConsumptionModel consumption = PlanningMRManager.GetConsumptionModel(DatabaseApp, CurrentPlanningMR, SelectedNotPlannedMaterial, CurrentPlanningMR.RangeFrom ?? DateTime.Now);
            List<ConsumptionModel> list = PlanningPostionList.ToList();
            list.Add(consumption);
            list = list.OrderBy(c => c.PlanningMRCons.Material.MaterialNo).ToList();
            PlanningPostionList = list;

            NotPlannedMaterialList.Remove(material);
            NotPlannedMaterialList = NotPlannedMaterialList.OrderBy(m => m.MaterialNo).ToList();
            SelectedNotPlannedMaterial = NotPlannedMaterialList.FirstOrDefault();
        }

        public bool IsEnabledAddMaterialToPlanning()
        {
            return
                SelectedNotPlannedMaterial != null
                && CurrentPlanningMR != null
                && CurrentPlanningMR.PlanningMRPhaseIndex == (short)MRPPlanningPhaseEnum.MaterialSelection;
        }

        #endregion

        #region BSO->ACMethod->Wizard -> Navigate to external dockument

        [ACMethodInfo(nameof(ShowOrderDialog), ConstApp.ShowProdOrder, 999, Description = "Opens the production order dialog for the production order partslist of the selected planning position.")]
        public void ShowOrderDialog()
        {
            if (!IsEnabledShowOrderDialog())
                return;

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo();
                info.Entities.Add(
                new PAOrderInfoEntry()
                {
                    EntityID = SelectedPlanningPostion.SelectedComponent.ProdOrderPartslistID,
                    EntityName = nameof(ProdOrderPartslist)
                });
                info.Entities.Add(
                new PAOrderInfoEntry()
                {
                    EntityID = SelectedPlanningMR.PlanningMRID,
                    EntityName = nameof(PlanningMR)
                });
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledShowOrderDialog()
        {
            return
                SelectedPlanningMR != null
                && SelectedPlanningPostion != null
                && SelectedPlanningPostion.SelectedComponent != null;
        }


        [ACMethodInfo(nameof(ShowSalesOrderDialog), "en{'Dialog sales Order'}de{'Dialog Auftrag'}", 999, Description = "Opens the sales order dialog for the sales order position of the selected planning position.")]
        public void ShowSalesOrderDialog()
        {
            if (!IsEnabledShowSalesOrderDialog())
                return;

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo();
                info.Entities.Add(
                new PAOrderInfoEntry()
                {
                    EntityID = SelectedPlanningPostion.SelectedOutOrderPos.OutOrderPosID,
                    EntityName = nameof(OutOrderPos)
                });
                info.Entities.Add(
                new PAOrderInfoEntry()
                {
                    EntityID = SelectedPlanningMR.PlanningMRID,
                    EntityName = nameof(PlanningMR)
                });
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledShowSalesOrderDialog()
        {
            return
                SelectedPlanningMR != null
                && SelectedPlanningPostion != null
                && SelectedPlanningPostion.SelectedOutOrderPos != null;
        }

        #endregion

        #region BSO->ACMethod -> Wizard -> Fulfillment

        public void LoadFulfillmentInOrder(MRPResult mrpResult)
        {
            string[] selectedMaterialNos = PlaningMaterialFilterList.Where(c => c.IsSelected).Select(c => c.MaterialNo).ToArray();
            DateTime[] selectedDays = PlanningDateFilterList.Where(c => c.IsSelected).Select(c => (DateTime)c.Value).ToArray();
            LoadFulfillmentInOrder(mrpResult, selectedMaterialNos, selectedDays);
        }

        public void LoadFulfillmentInOrder(MRPResult mrpResult, string[] selectedMaterialNos, DateTime[] dateTimes)
        {
            FulfillmentInOrderList =
                mrpResult
                .PlanningPosition
                .Where(c =>
                    c.FulfillmentInOrderPosition != null
                    && (!selectedMaterialNos.Any() || selectedMaterialNos.Contains(c.PlanningMRCons.Material.MaterialNo))
                    && (!dateTimes.Any() || dateTimes.Contains(c.PlanningMRCons.ConsumptionDate))
                )
                .OrderBy(c => c.PlanningMRCons.Material.MaterialNo)
                .ThenBy(c => c.PlanningMRCons.ConsumptionDate)
                .ToList();
        }

        public void LoadFulfillmentProduction(MRPResult mrpResult)
        {
            string[] selectedMaterialNos = PlaningMaterialFilterList.Where(c => c.IsSelected).Select(c => c.MaterialNo).ToArray();
            DateTime[] selectedDays = PlanningDateFilterList.Where(c => c.IsSelected).Select(c => (DateTime)c.Value).ToArray();
            LoadFulfillmentProduction(mrpResult, selectedMaterialNos, selectedDays);
        }

        public void LoadFulfillmentProduction(MRPResult mrpResult, string[] selectedMaterialNos, DateTime[] dateTimes)
        {
            FulfillmentProdOrderPartslistList =
                mrpResult
                .PlanningPosition
                .Where(c =>
                    c.FulfillmentProdOrderPartslist != null
                    && (!selectedMaterialNos.Any() || selectedMaterialNos.Contains(c.PlanningMRCons.Material.MaterialNo))
                    && (!dateTimes.Any() || dateTimes.Contains(c.PlanningMRCons.ConsumptionDate))
                )
                .OrderBy(c => c.PlanningMRCons.Material.MaterialNo)
                .ThenBy(c => c.PlanningMRCons.ConsumptionDate)
                .ToList();
        }

        #endregion

        #endregion

        #region  #region BSO->ACMethod->Fullfilment

        /// <summary>
        /// Source Property: FilterFullfilmentProdOrderPartslist
        /// </summary>
        [ACMethodInfo(nameof(FilterFullfilmentProdOrderPartslist), ConstApp.Search, 999, Description = "Reloads the FulfillmentProdOrderPartslistList filtered by the selected materials (PlaningMaterialFilterList) and planning days (PlanningDateFilterList).")]
        public void FilterFullfilmentProdOrderPartslist()
        {
            if (!IsEnabledFilterFullfilmentProdOrderPartslist())
                return;
            LoadFulfillmentProduction(mRPResult);
        }

        public bool IsEnabledFilterFullfilmentProdOrderPartslist()
        {
            return FulfillmentProdOrderPartslistList != null && FulfillmentProdOrderPartslistList.Any();
        }


        /// <summary>
        /// Source Property: FilterFullfilmentInOrder
        /// </summary>
        [ACMethodInfo(nameof(FilterFullfilmentInOrder), ConstApp.Search, 999, Description = "Reloads the FulfillmentInOrderList filtered by the selected materials (PlaningMaterialFilterList) and planning days (PlanningDateFilterList).")]
        public void FilterFullfilmentInOrder()
        {
            if (!IsEnabledFilterFullfilmentInOrder())
                return;
            LoadFulfillmentInOrder(mRPResult);
        }

        public bool IsEnabledFilterFullfilmentInOrder()
        {
            return FulfillmentInOrderList != null && FulfillmentInOrderList.Any();
        }

        #endregion

        #region MRP Specific Operations
        [ACMethodInfo("RunMRPCalculation", "en{'Run MRP Calculation'}de{'MRP Berechnung starten'}", 100, Description = "Runs the MRP calculation for the planning horizon in a background worker: clears existing planning data, analyzes demands and supplies, explodes the BOM, consolidates the requirements and saves the results. Creates a new planning first if none is selected.")]
        public async Task RunMRPCalculation()
        {
            if (!IsEnabledRunMRPCalculation())
                return;

            // Create new planning if none selected
            if (CurrentPlanningMR == null)
            {
                New();
            }

            // Update planning horizon
            CurrentPlanningMR.RangeFrom = PlanningHorizonFrom;
            CurrentPlanningMR.RangeTo = PlanningHorizonTo;

            BackgroundWorker.RunWorkerAsync(BGWorkerMethod_RunMRP);
            await ShowDialogAsync(this, DesignNameProgressBar);
        }

        public bool IsEnabledRunMRPCalculation()
        {
            return !BackgroundWorker.IsBusy && PlanningHorizonFrom < PlanningHorizonTo;
        }

        [ACMethodInfo("ActivatePlanning", "en{'Activate Planning'}de{'Planung aktivieren'}", 101, Description = "Asks for confirmation (Question50098) and activates the current planning in a background worker: production orders are created from the planning proposals.")]
        public async Task ActivatePlanning()
        {
            if (!IsEnabledActivatePlanning())
                return;

            Global.MsgResult result = await Messages.QuestionAsync(this, "Question50098", Global.MsgResult.Yes, false, CurrentPlanningMR.PlanningMRNo);
            if (result == Global.MsgResult.Yes)
            {
                BackgroundWorker.RunWorkerAsync(BGWorkerMethod_ActivatePlanning);
                await ShowDialogAsync(this, DesignNameProgressBar);
            }
        }

        public bool IsEnabledActivatePlanning()
        {
            return !BackgroundWorker.IsBusy;
            //CurrentPlanningMR != null &&
            //CurrentPlanningMR.PlanningMRProposal_PlanningMR.Any();
        }

        [ACMethodInfo("RefreshPlanningData", "en{'Refresh Planning Data'}de{'Planungsdaten aktualisieren'}", 102, Description = "Reloads the planning details of the current planning from the database.")]
        public void RefreshPlanningData()
        {
            LoadPlanningDetails();
        }

        public bool IsEnabledRefreshPlanningData()
        {
            return CurrentPlanningMR != null;
        }
        #endregion

        #region BSO -> Method overrides
        public override Global.ControlModes OnGetControlModes(IVBContent vbControl)
        {
            Global.ControlModes result = base.OnGetControlModes(vbControl);
            if (vbControl != null && !string.IsNullOrEmpty(vbControl.VBContent))
            {
                switch (vbControl.VBContent)
                {
                    case nameof(CurrentPlanningMR) + "\\" + nameof(PlanningMR.RangeFrom):
                    case nameof(CurrentPlanningMR) + "\\" + nameof(PlanningMR.RangeTo):
                        if (CurrentPlanningMR != null && CurrentPlanningMR.PlanningMRPhaseIndex > (short)MRPPlanningPhaseEnum.PlanDefinition)
                        {
                            result = Global.ControlModes.Disabled;
                        }
                        break;
                }
            }
            return result;
        }
        #endregion

        #endregion

        #region Private Methods
        private void LoadPlanningDetails()
        {
            if (CurrentPlanningMR == null)
            {
                //PlanningPositions = null;
                //PlanningProposals = null;
                return;
            }

            using (DatabaseApp dbApp = new DatabaseApp())
            {
                var planningMR = dbApp.PlanningMR
                    .Where(p => p.PlanningMRID == CurrentPlanningMR.PlanningMRID)
                    .FirstOrDefault();

                if (planningMR != null)
                {
                    //PlanningPositions = planningMR.PlanningMRPos_PlanningMR.OrderBy(p => p.ExpectedBookingDate).ToList();
                    //PlanningProposals = planningMR.PlanningMRProposal_PlanningMR.ToList();
                    //ConsumptionForecasts = planningMR.PlanningMRCons_PlanningMR.OrderBy(c => c.ConsumptionDate).ToList();
                }
            }
        }
        #endregion

        #region BackgroundWorker

        #region BackgroundWorker - > Methods
        public override void BgWorkerDoWork(object sender, DoWorkEventArgs e)
        {
            base.BgWorkerDoWork(sender, e);
            ACBackgroundWorker worker = sender as ACBackgroundWorker;
            string command = e.Argument.ToString();

            worker.ProgressInfo.OnlyTotalProgress = true;
            worker.ProgressInfo.AddSubTask(command, 0, 9);
            string message = Translator.GetTranslation("en{'Running {0}...'}de{'{0} läuft...'}");
            worker.ProgressInfo.ReportProgress(command, 0, string.Format(message, command));

            switch (command)
            {
                case nameof(DoLoadMRPData):
                    mRPResult = DoLoadMRPData(CurrentPlanningMR);
                    e.Result = DoPlanningForward(false);
                    break;
                case nameof(DoPlanningForward):
                    e.Result = DoPlanningForward(!FilterWizardPreviewOnly);
                    break;
                case nameof(DoPlanningBackward):
                    e.Result = DoPlanningBackward(!FilterWizardPreviewOnly);
                    break;
                case BGWorkerMethod_RunMRP:
                    e.Result = ExecuteMRPCalculation(worker);
                    break;
                case BGWorkerMethod_ActivatePlanning:
                    e.Result = ActivatePlanningExecution(worker);
                    break;
                case BGWorkerMethod_DeletePlanning:
                    MsgWithDetails msg = PlanningMRManager.DeletePlanningMR(DatabaseApp, CurrentPlanningMR);
                    e.Result = new MRPResult()
                    {
                        Msg = msg
                    };
                    break;
            }
        }

        public override void BgWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            base.BgWorkerCompleted(sender, e);
            CloseWindow(this, DesignNameProgressBar);

            ACBackgroundWorker worker = sender as ACBackgroundWorker;
            string command = worker.EventArgs.Argument.ToString();

            if (e.Cancelled)
            {
                //MRPCalculationStatus = $"Operation {command} canceled by user!";
                Messages.InfoAsync(this, "Info50075", false, command);
            }
            else if (e.Error != null)
            {
                //MRPCalculationStatus = $"Error in {command}: {e.Error.Message}";
                Messages.ErrorAsync(this, "Error50076", false, command, e.Error.Message);
            }
            else if (e.Result != null)
            {
                mRPResult = e.Result as MRPResult;
                if (mRPResult != null)
                {
                    if (mRPResult.Msg != null && !mRPResult.Msg.IsSucceded())
                    {
                        Messages.MsgAsync(mRPResult.Msg);
                        //MRPCalculationStatus = "MRP Calculation failed - see messages for details";
                    }
                    else
                    {
                        switch (command)
                        {
                            case nameof(DoLoadMRPData):
                                // Do distribute data
                                DoPlanningBackwardForwardFinish(command, mRPResult);
                                SetSelectedPlanningPhase(mRPResult.CurrentPlanningPhase);
                                CurrentLayoutEnum = MRPPlanningLayoutEnum.Wizard;
                                WizardLayoutEnum = (MRPPlanningPhaseEnum)SelectedPlanningPhase.Value;
                                break;
                            case nameof(DoPlanningForward):
                            case nameof(DoPlanningBackward):
                                DoPlanningBackwardForwardFinish(command, mRPResult);
                                SetSelectedPlanningPhase(mRPResult.CurrentPlanningPhase);
                                if (CurrentPlanningMR.PlanningMRPhaseIndex == (short)MRPPlanningPhaseEnum.Finished)
                                {
                                    CurrentLayoutEnum = MRPPlanningLayoutEnum.Preview;
                                }
                                else
                                {
                                    CurrentLayoutEnum = MRPPlanningLayoutEnum.Wizard;
                                    WizardLayoutEnum = (MRPPlanningPhaseEnum)SelectedPlanningPhase.Value;
                                }

                                if (mRPResult.CurrentPlanningPhase == MRPPlanningPhaseEnum.FulfillmentProduction)
                                {
                                    LoadFulfillmentProduction(mRPResult);
                                }
                                else if (mRPResult.CurrentPlanningPhase == MRPPlanningPhaseEnum.FulfillmentInOrder)
                                {
                                    LoadFulfillmentInOrder(mRPResult);
                                }
                                OnPropertyChanged(CurrentLayout);
                                break;
                            case BGWorkerMethod_RunMRP:
                                //MRPCalculationStatus = $"MRP Calculation completed successfully. Created {result.CreatedProposals} proposals.";
                                Messages.InfoAsync(this, "Info50077", false, mRPResult.CreatedProposals);
                                LoadPlanningDetails();
                                break;
                            case BGWorkerMethod_ActivatePlanning:
                                Messages.InfoAsync(this, "Info50078", false, mRPResult.CreatedOrders);
                                break;
                            case BGWorkerMethod_DeletePlanning:
                                if (mRPResult.Msg != null && !mRPResult.Msg.IsSucceded())
                                {
                                    Messages.MsgAsync(mRPResult.Msg);
                                }
                                Search();
                                break;
                        }
                    }
                }
            }
        }

        private void DoPlanningBackwardForwardFinish(string command, MRPResult mRPResult)
        {
            PlanningPostionList = mRPResult.PlanningPosition;
            SelectedPlanningPostion = PlanningPostionList.FirstOrDefault();
            if (mRPResult.CurrentPlanningPhase == MRPPlanningPhaseEnum.MaterialSelection)
            {
                string[] plannedMaterialNos = mRPResult.PlanningPosition.Select(p => p.PlanningMRCons.Material.MaterialNo).ToArray();
                NotPlannedMaterialList =
                    DatabaseApp
                    .Material
                    .Where(c =>
                                c.MRPProcedureIndex > 0
                                && !plannedMaterialNos.Contains(c.MaterialNo))
                    .OrderBy(m => m.MaterialNo)
                    .ToList();
                SelectedNotPlannedMaterial = NotPlannedMaterialList.FirstOrDefault();
            }
        }

        #endregion

        #region BackgroundWorker - > DoMethods

        MRPResult mRPResult;
        private MRPResult DoLoadMRPData(PlanningMR planningMR)
        {
            MRPResult mRPResult = new MRPResult
            {
                PlanningMR = planningMR
            };
            return mRPResult;
        }

        private MRPResult DoPlanningForward(bool doStepForward)
        {
            if (doStepForward)
            {
                mRPResult.CurrentPlanningPhase = PlanningMRManager.IncreaseIndex(mRPResult.CurrentPlanningPhase);
            }
            bool doJobStepForward = (CurrentPlanningMR.MRPPlanningPhase + 1) == mRPResult.CurrentPlanningPhase;
            if (doStepForward && doJobStepForward)
            {
                mRPResult = PlanningMRManager.DoPlanningForward(DatabaseApp, ProdOrderManager, mRPResult);
            }
            mRPResult = PlanningMRManager.DoStepLoad(DatabaseApp, mRPResult, doStepForward && doJobStepForward);



            return mRPResult;
        }

        public MRPResult DoPlanningBackward(bool decreaseIndex = false)
        {
            MRPPlanningPhaseEnum selectedPlanningPhase = CurrentPlanningMR.MRPPlanningPhase;
            if (SelectedPlanningPhase != null)
            {
                selectedPlanningPhase = (MRPPlanningPhaseEnum)SelectedPlanningPhase.Value;
            }
            selectedPlanningPhase = PlanningMRManager.DecreaseIndex(selectedPlanningPhase);
            return PlanningMRManager.DoPlanningBackward(DatabaseApp, CurrentPlanningMR, mRPResult, selectedPlanningPhase, decreaseIndex);
        }

        private MRPResult ExecuteMRPCalculation(ACBackgroundWorker worker)
        {
            MRPResult result = new MRPResult();
            try
            {
                using (DatabaseApp dbApp = new DatabaseApp())
                {
                    worker.ProgressInfo.ReportProgress("RunMRP", 1, "Phase 1: Clearing existing planning data...");

                    // Phase 1: Clear existing planning data
                    ClearExistingPlanningData(dbApp);

                    worker.ProgressInfo.ReportProgress("RunMRP", 2, "Phase 2: Analyzing current demands...");

                    // Phase 2: Calculate current positions (demands and supplies)
                    CalculateCurrentPositions(dbApp, worker);

                    worker.ProgressInfo.ReportProgress("RunMRP", 4, "Phase 3: Performing BOM explosion...");

                    // Phase 3: BOM explosion and planned order creation
                    PerformBOMExplosion(dbApp, worker);

                    worker.ProgressInfo.ReportProgress("RunMRP", 7, "Phase 4: Consolidating requirements...");

                    // Phase 4: Consolidate material requirements
                    ConsolidateMaterialRequirements(dbApp, worker);

                    worker.ProgressInfo.ReportProgress("RunMRP", 8, "Phase 5: Saving results...");

                    // Save changes
                    MsgWithDetails saveMsg = dbApp.ACSaveChanges();
                    if (saveMsg != null)
                    {
                        result.Msg = saveMsg;
                    }
                    else
                    {
                        // result.CreatedProposals = CurrentPlanningMR.PlanningMRProposal_PlanningMR.Count();
                    }

                    worker.ProgressInfo.ReportProgress("RunMRP", 9, "MRP Calculation completed!");
                }
            }
            catch (Exception ex)
            {
                result.Msg = new MsgWithDetails() { };
                result.Msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = ex.Message });
            }

            return result;
        }

        private void ClearExistingPlanningData(DatabaseApp dbApp)
        {
            //var existingPositions = dbApp.PlanningMRPos.Where(p => /*p.PlanningMRID == CurrentPlanningMR.PlanningMRID*/).ToList();
            //var existingProposals = dbApp.PlanningMRProposal.Where(p => p.PlanningMRID == CurrentPlanningMR.PlanningMRID).ToList();
            //var existingConsumption = dbApp.PlanningMRCons.Where(p => p.PlanningMRID == CurrentPlanningMR.PlanningMRID).ToList();

            //foreach (var pos in existingPositions)
            //    dbApp.PlanningMRPos.DeleteObject(pos);

            //foreach (var prop in existingProposals)
            //    dbApp.PlanningMRProposal.DeleteObject(prop);

            //foreach (var cons in existingConsumption)
            //    dbApp.PlanningMRCons.DeleteObject(cons);
        }

        private void CalculateCurrentPositions(DatabaseApp dbApp, ACBackgroundWorker worker)
        {
            // Get all open sales orders within planning horizon
            var openOutOrders = dbApp.OutOrderPos
                .Where(o => o.TargetDeliveryDate >= PlanningHorizonFrom &&
                           o.TargetDeliveryDate <= PlanningHorizonTo &&
                           o.MDOutOrderPosState.MDKey == "InProgress")
                .ToList();

            foreach (var outOrderPos in openOutOrders)
            {
                var planningPos = PlanningMRPos.NewACObject(dbApp, CurrentPlanningMR);
                //planningPos.MaterialID = outOrderPos.MaterialID;
                planningPos.OutOrderPosID = outOrderPos.OutOrderPosID;
                planningPos.StoreQuantityUOM = -outOrderPos.TargetQuantityUOM; // Negative = demand
                // planningPos.ExpectedBookingDate = outOrderPos.TargetDeliveryDate ?? DateTime.Now;

                //CurrentPlanningMR.PlanningMRPos_PlanningMR.Add(planningPos);
            }

            // Get all active production orders within planning horizon
            var activeProdOrders = dbApp.ProdOrderPartslist
                //.Where(p => p.TargetDeliveryDate >= PlanningHorizonFrom &&
                //           p.TargetDeliveryDate <= PlanningHorizonTo &&
                //           p.MDProdOrderState.MDKey == "InProgress")
                .ToList();

            foreach (var prodOrderPartslist in activeProdOrders)
            {
                // Add as supply (positive quantity)
                var supplyPos = PlanningMRPos.NewACObject(dbApp, CurrentPlanningMR);
                //supplyPos.MaterialID = prodOrderPartslist.Partslist.MaterialID;
                supplyPos.ProdOrderPartslistID = prodOrderPartslist.ProdOrderPartslistID;
                // supplyPos.StoreQuantityUOM = prodOrderPartslist.TargetQuantityUOM; // Positive = supply
                // supplyPos.ExpectedBookingDate = prodOrderPartslist.TargetDeliveryDate ?? DateTime.Now;

                //CurrentPlanningMR.PlanningMRPos_PlanningMR.Add(supplyPos);

                // Add component demands (negative quantities)
                foreach (var bomPos in prodOrderPartslist.ProdOrderPartslistPos_ProdOrderPartslist
                    .Where(p => p.MaterialPosTypeIndex == (int)GlobalApp.MaterialPosTypes.InwardRoot))
                {
                    var demandPos = PlanningMRPos.NewACObject(dbApp, CurrentPlanningMR);
                    //demandPos.MaterialID = bomPos.MaterialID;
                    demandPos.ProdOrderPartslistPosID = bomPos.ProdOrderPartslistPosID;
                    demandPos.StoreQuantityUOM = -bomPos.TargetQuantityUOM; // Negative = demand
                    // demandPos.ExpectedBookingDate = (prodOrderPartslist.TargetDeliveryDate ?? DateTime.Now).AddDays(-2); // Lead time

                    //CurrentPlanningMR.PlanningMRPos_PlanningMR.Add(demandPos);
                }
            }

            // Add consumption forecasts for consumption-controlled materials
            if (IncludeConsumptionForecast)
            {
                AddConsumptionForecasts(dbApp);
            }
        }

        private void AddConsumptionForecasts(DatabaseApp dbApp)
        {
            // Get materials with consumption-based MRP procedure
            var consumptionMaterials = dbApp.Material
                //.Where(m => m.MRPProcedure == (int)MRPProcedureEnum.ConsumptionBased)
                .ToList();

            foreach (var material in consumptionMaterials)
            {
                // Calculate consumption forecast based on historical data
                var historicalConsumption = CalculateHistoricalConsumption(dbApp, material);

                if (historicalConsumption > 0)
                {
                    // Create consumption forecast entries for each week in planning horizon
                    DateTime currentDate = PlanningHorizonFrom;
                    while (currentDate <= PlanningHorizonTo)
                    {
                        var consumption = PlanningMRCons.NewACObject(dbApp, CurrentPlanningMR);
                        consumption.MaterialID = material.MaterialID;
                        consumption.ConsumptionDate = currentDate;
                        consumption.EstimatedQuantityUOM = historicalConsumption / 12; // Weekly consumption
                        consumption.RequiredQuantityUOM = consumption.EstimatedQuantityUOM;

                        CurrentPlanningMR.PlanningMRCons_PlanningMR.Add(consumption);

                        // Add corresponding demand position
                        var demandPos = PlanningMRPos.NewACObject(dbApp, CurrentPlanningMR);
                        //demandPos.MaterialID = material.MaterialID;
                        // demandPos.PlanningMRConsumptionID = consumption.PlanningMRConsID;
                        demandPos.StoreQuantityUOM = -consumption.RequiredQuantityUOM;
                        // demandPos.ExpectedBookingDate = currentDate;

                        //CurrentPlanningMR.PlanningMRPos_PlanningMR.Add(demandPos);

                        currentDate = currentDate.AddDays(7); // Weekly periods
                    }
                }
            }
        }

        private double CalculateHistoricalConsumption(DatabaseApp dbApp, Material material)
        {
            // Calculate average monthly consumption based on last 6 months
            DateTime sixMonthsAgo = DateTime.Now.AddMonths(-6);

            var historicalBookings = dbApp.FacilityBooking
                .Where(b => b.OutwardMaterialID == material.MaterialID &&
                           b.InsertDate >= sixMonthsAgo)
                .Sum(b => b.OutwardTargetQuantity);

            return historicalBookings / 6; // Monthly average
        }

        private void PerformBOMExplosion(DatabaseApp dbApp, ACBackgroundWorker worker)
        {
            //// Get all uncovered demand positions
            //var uncoveredDemands = CurrentPlanningMR.PlanningMRCons_PlanningMR.SelectMany(c => c.PlanningMRPos_PlanningMRCons)
            //    //.Where(p => p.StoreQuantityUOM < 0 && p.ReqPlanningMRProposalID == null)
            //    .GroupBy(p => p.PlanningMRCons.MaterialID)
            //    .Select(g => new { MaterialID = g.Key, TotalDemand = g.Sum(p => p.StoreQuantityUOM) })
            //    .Where(g => g.TotalDemand < 0)
            //    .ToList();

            //foreach (var demand in uncoveredDemands)
            //{
            //    var material = dbApp.Material.FirstOrDefault(m => m.MaterialID == demand.MaterialID);
            //    if (material == null) continue;

            //    // Determine if this should be produced or purchased
            //    var activePartslist = dbApp.Partslist
            //        .Where(p => p.MaterialID == material.MaterialID && p.DeleteDate == null)
            //        .OrderByDescending(p => p.PartslistVersion)
            //        .FirstOrDefault();

            //    if (activePartslist != null && material.ProductionMaterialID == null)
            //    {
            //        // Create production proposal
            //        CreateProductionProposal(dbApp, material, activePartslist, Math.Abs(demand.TotalDemand));
            //    }
            //    else
            //    {
            //        // Create purchase proposal
            //        CreatePurchaseProposal(dbApp, material, Math.Abs(demand.TotalDemand));
            //    }
            //}
        }

        private void CreateProductionProposal(DatabaseApp dbApp, Material material, Partslist partslist, double quantity)
        {
            // Create production order proposal
            string prodOrderNo = Root.NoManager.GetNewNo(Database, typeof(ProdOrder), ProdOrder.NoColumnName, ProdOrder.FormatNewNo, this);
            var prodOrder = ProdOrder.NewACObject(dbApp, null, prodOrderNo);

            var prodOrderPartslist = ProdOrderPartslist.NewACObject(dbApp, prodOrder);
            prodOrderPartslist.PartslistID = partslist.PartslistID;
            //prodOrderPartslist.TargetQuantityUOM = quantity;
            //prodOrderPartslist.TargetDeliveryDate = DateTime.Now.AddDays(7); // Default lead time

            prodOrder.ProdOrderPartslist_ProdOrder.Add(prodOrderPartslist);

            var proposal = PlanningMRProposal.NewACObject(dbApp, CurrentPlanningMR);
            proposal.ProdOrder = prodOrder;
            proposal.ProdOrderPartslist = prodOrderPartslist;

            CurrentPlanningMR.PlanningMRProposal_PlanningMR.Add(proposal);

            // Update demand positions to reference this proposal
            //var demandPositions = CurrentPlanningMR.PlanningMRCons_PlanningMR.SelectMany(c => c.PlanningMRPos_PlanningMRCons)
            //    .Where(p => p.PlanningMRCons.MaterialID == material.MaterialID && p.StoreQuantityUOM < 0)
            //    .ToList();

            //foreach (var pos in demandPositions)
            //{
            //    pos.ReqPlanningMRProposalID = proposal.PlanningMRProposalID;
            //}

            // Explode BOM components
            //foreach (var bomPos in partslist.PartslistPos_Partslist.Where(p => p.MaterialPosTypeIndex == (int)GlobalApp.MaterialPosTypes.InwardRoot))
            //{
            //    var componentDemand = PlanningMRPos.NewACObject(dbApp, CurrentPlanningMR);
            //    componentDemand.MaterialID = bomPos.MaterialID;
            //    componentDemand.StoreQuantityUOM = -(bomPos.TargetQuantityUOM * quantity); // Negative = demand
            //    // componentDemand.ExpectedBookingDate = prodOrderPartslist.TargetDeliveryDate.Value.AddDays(-2);

            //    CurrentPlanningMR.PlanningMRPos_PlanningMR.Add(componentDemand);
            //}
        }

        private void CreatePurchaseProposal(DatabaseApp dbApp, Material material, double quantity)
        {
            // Create purchase order proposal
            string inOrderNo = Root.NoManager.GetNewNo(Database, typeof(InOrder), InOrder.NoColumnName, InOrder.FormatNewNo, this);
            var inOrder = InOrder.NewACObject(dbApp, null, inOrderNo);
            inOrder.InOrderDate = DateTime.Now;
            inOrder.TargetDeliveryDate = DateTime.Now.AddDays(14); // Default purchase lead time

            var proposal = PlanningMRProposal.NewACObject(dbApp, CurrentPlanningMR);
            proposal.InOrder = inOrder;

            CurrentPlanningMR.PlanningMRProposal_PlanningMR.Add(proposal);

            // Update demand positions to reference this proposal
            //var demandPositions = CurrentPlanningMR.PlanningMRCons_PlanningMR.SelectMany(c => c.PlanningMRPos_PlanningMRCons)
            //    .Where(p => p.PlanningMRCons.MaterialID == material.MaterialID && p.StoreQuantityUOM < 0)
            //    .ToList();

            //foreach (var pos in demandPositions)
            //{
            //    //pos.ReqPlanningMRProposalID = proposal.PlanningMRProposalID;
            //}
        }

        private void ConsolidateMaterialRequirements(DatabaseApp dbApp, ACBackgroundWorker worker)
        {
            //// Group uncovered demands by material and consolidate into single proposals
            //var materialGroups = CurrentPlanningMR.PlanningMRCons_PlanningMR.SelectMany(c => c.PlanningMRPos_PlanningMRCons)
            //    .Where(p => p.StoreQuantityUOM < 0)
            //    .GroupBy(p => new { p.PlanningMRCons.MaterialID, RequestDate = DateTime.Now /*p.ExpectedBookingDate.Date*/ })
            //    .Where(g => g.Sum(p => p.StoreQuantityUOM) < 0)
            //    .ToList();

            //foreach (var group in materialGroups)
            //{
            //    var material = dbApp.Material.FirstOrDefault(m => m.MaterialID == group.Key.MaterialID);
            //    if (material == null) continue;

            //    double totalQuantity = Math.Abs(group.Sum(p => p.StoreQuantityUOM));

            //    // Check if we should consolidate multiple small demands into one larger proposal
            //    var existingProposals = CurrentPlanningMR.PlanningMRProposal_PlanningMR
            //        .Where(p => (p.ProdOrderPartslist != null && p.ProdOrderPartslist.Partslist.MaterialID == material.MaterialID) ||
            //                   (p.InOrder != null)) // For purchases, we'd need to check InOrderPos
            //        .ToList();

            //    // Consolidation logic would go here
            //    // For now, we'll create individual proposals as done in PerformBOMExplosion
            //}
        }

        private MRPResult ActivatePlanningExecution(ACBackgroundWorker worker)
        {
            MRPResult result = new MRPResult();

            try
            {
                using (DatabaseApp dbApp = new DatabaseApp())
                {
                    var planningMR = dbApp.PlanningMR
                        .Where(p => p.PlanningMRID == CurrentPlanningMR.PlanningMRID)
                        .FirstOrDefault();

                    if (planningMR == null)
                    {
                        result.Msg = new MsgWithDetails();
                        result.Msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = "Planning not found" });
                        return result;
                    }

                    worker.ProgressInfo.ReportProgress("ActivatePlanning", 1, "Creating production orders...");

                    int createdOrders = 0;

                    // Activate production order proposals
                    foreach (var proposal in planningMR.PlanningMRProposal_PlanningMR.Where(p => p.ProdOrder != null))
                    {
                        var prodOrder = proposal.ProdOrder;

                        // Change state from planned to active
                        var inProgressState = dbApp.MDProdOrderState.FirstOrDefault(s => s.MDKey == "InProgress");
                        if (inProgressState != null)
                        {
                            prodOrder.MDProdOrderStateID = inProgressState.MDProdOrderStateID;

                            foreach (var partslist in prodOrder.ProdOrderPartslist_ProdOrder)
                            {
                                partslist.MDProdOrderStateID = inProgressState.MDProdOrderStateID;
                            }
                        }

                        createdOrders++;
                    }

                    // Activate purchase order proposals
                    foreach (var proposal in planningMR.PlanningMRProposal_PlanningMR.Where(p => p.InOrder != null))
                    {
                        var inOrder = proposal.InOrder;

                        // Change state from planned to active
                        var inProgressState = dbApp.MDInOrderState.FirstOrDefault(s => s.MDKey == "InProgress");
                        if (inProgressState != null)
                        {
                            inOrder.MDInOrderStateID = inProgressState.MDInOrderStateID;
                        }

                        createdOrders++;
                    }

                    worker.ProgressInfo.ReportProgress("ActivatePlanning", 8, "Saving activated orders...");

                    MsgWithDetails saveMsg = dbApp.ACSaveChanges();
                    if (saveMsg != null)
                    {
                        result.Msg = saveMsg;
                    }
                    else
                    {
                        result.CreatedOrders = createdOrders;
                    }
                }
            }
            catch (Exception ex)
            {
                result.Msg = new MsgWithDetails();
                result.Msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = ex.Message });
            }

            return result;
        }

        #endregion

        #region Helper Methods

        private void SetSelectedPlanningPhase(MRPPlanningPhaseEnum planningMRPhase)
        {
            SelectedPlanningPhase = PlanningPhaseList.Where(c => (short)c.Value == (short)planningMRPhase).FirstOrDefault();
        }

        private string GetLayout(string designName)
        {
            if ((CONST_WizardPlan + MRPPlanningPhaseEnum.MaterialSelection.ToString()) == designName && CurrentPlanningMR != null && CurrentPlanningMR.MRPPlanningPhase > MRPPlanningPhaseEnum.MaterialSelection)
            {
                designName = designName + "ReadOnly";
            }
            gip.core.datamodel.ACClassDesign acClassDesign = ACType.GetDesign(this, Global.ACUsages.DULayout, Global.ACKinds.DSDesignLayout, designName);
            string layoutXAML = "<vb:VBDockPanel></vb:VBDockPanel>";
            if (acClassDesign != null)
            {
                layoutXAML = acClassDesign.XAMLDesign;
                // Remember the last design for potential save on successful layout load
                _lastACClassDesign = acClassDesign;
            }
            return layoutXAML;
        }

        #endregion

        #endregion
    }

}