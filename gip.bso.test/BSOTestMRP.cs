using gip.core.autocomponent;
using gip.core.datamodel;
using gip.mes.autocomponent;
using gip.mes.datamodel;
using gip.mes.facility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace gip.bso.test
{
    /// <summary>
    /// Test-data BSO for the MRP playground — tabbed WPF redesign (2026-12-01).
    /// Tab 1 "Material MRP procedure": search materials by No/Name, three-state IsIntermediate
    /// filter, bulk-change MRPProcedureIndex for the CHECKED rows (IsSelected — iPlus pattern:
    /// editing happens through the bulk command + dropdown, never directly in the grid).
    /// Tab 2 "Test Sales Orders": generate [MRP-SIM] OutOrders for the shared period,
    /// optionally restricted to the checked materials.
    /// Tab 3 "Cleanup": delete the [MRP-SIM] OutOrders of the shared period.
    /// All tabs share the period From-To (default: Monday-Sunday of the CURRENT week) with
    /// Previous/This/Next-week buttons.
    /// Thin orchestrator: every command = one MRPPlanningManager_TestData call + message display.
    /// </summary>
    [ACClassInfo(Const.PackName_VarioDevelopment, "en{'BSOTestMRP'}de{'BSOTestMRP'}", Global.ACKinds.TACBSO, Global.ACStorableTypes.NotStorable, true, true)]
    public class BSOTestMRP : ACBSOvb
    {
        #region c´tors

        public BSOTestMRP(gip.core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
            : base(acType, content, parentACObject, parameter, acIdentifier)
        {
        }

        public override bool ACInit(Global.ACStartTypes startChildMode = Global.ACStartTypes.Automatic)
        {
            if (!base.ACInit(startChildMode))
                return false;
            ResetPeriodToThisWeek();
            // Default filter: WithoutIntermediates (IsIntermediate = false).
            _SelectedFilterIsIntermediateType = FilterIsIntermediateTypeList
                .FirstOrDefault(c => (IsIntermediateFilterEnum)(short)c.Value == IsIntermediateFilterEnum.WithoutIntermediates);
            return true;
        }

        public override async Task<bool> ACDeInit(bool deleteACClassTask = false)
        {
            return await base.ACDeInit(deleteACClassTask);
        }

        #endregion

        #region Manager access

        private MRPPlanningManager _TestDataManager;
        /// <summary>Test-data manager (service instance, same ACComponent as the planning workflow uses).</summary>
        public MRPPlanningManager TestDataManager
        {
            get
            {
                if (_TestDataManager == null)
                    _TestDataManager = MRPPlanningManager.ACRefToServiceInstance(this).ValueT;
                return _TestDataManager;
            }
        }

        #endregion

        #region Properties -> shared period (all tabs)

        private DateTime _TestPeriodFrom;
        /// <summary>Period start, inclusive (default: Monday of the current week).</summary>
        [ACPropertyInfo(200, nameof(TestPeriodFrom), "en{'Period from'}de{'Zeitraum von'}")]
        public DateTime TestPeriodFrom
        {
            get { return _TestPeriodFrom; }
            set
            {
                if (_TestPeriodFrom != value)
                {
                    _TestPeriodFrom = value;
                    OnPropertyChanged();
                    ResetSimOutOrderList();
                }
            }
        }

        private DateTime _TestPeriodTo;
        /// <summary>Period end, inclusive (default: Sunday of the current week).</summary>
        [ACPropertyInfo(201, nameof(TestPeriodTo), "en{'Period to'}de{'Zeitraum bis'}")]
        public DateTime TestPeriodTo
        {
            get { return _TestPeriodTo; }
            set
            {
                if (_TestPeriodTo != value)
                {
                    _TestPeriodTo = value;
                    OnPropertyChanged();
                    ResetSimOutOrderList();
                }
            }
        }

        private void ResetPeriodToThisWeek()
        {
            DateTime today = DateTime.Today;
            int daysSinceMonday = ((int)today.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
            _TestPeriodFrom = today.AddDays(-daysSinceMonday);
            _TestPeriodTo = _TestPeriodFrom.AddDays(6);
            OnPropertyChanged(nameof(TestPeriodFrom));
            OnPropertyChanged(nameof(TestPeriodTo));
            ResetSimOutOrderList();
        }

        #endregion

        #region Properties -> Tab 1 material filter

        private bool _SelectAllMaterial = false;
        [ACPropertyInfo(9999)]
        public bool SelectAllMaterial
        {
            get => _SelectAllMaterial;
            set
            {
                _SelectAllMaterial = value;
                ChangeMaterialSelection(value);
                OnPropertyChanged();
            }
        }

        private void ChangeMaterialSelection(bool value)
        {
            if (MaterialList != null)
                foreach (var material in MaterialList)
                    material.IsSelected = value;
        }

        private bool _IsMaterialInOutOrder;
        /// <summary>Free-text search over MaterialNo / MaterialName1 (empty = no text filter).</summary>
        [ACPropertyInfo(202, nameof(IsMaterialInOutOrder), "en{'In Sales orders'}de{'In Sales orders)'}")]
        public bool IsMaterialInOutOrder
        {
            get { return _IsMaterialInOutOrder; }
            set
            {
                if (_IsMaterialInOutOrder != value)
                {
                    _IsMaterialInOutOrder = value;
                    OnPropertyChanged();
                }
            }
        }

        private string _MaterialSearchText;
        /// <summary>Free-text search over MaterialNo / MaterialName1 (empty = no text filter).</summary>
        [ACPropertyInfo(202, nameof(MaterialSearchText), "en{'Search (No / Name)'}de{'Suche (Nr. / Name)'}")]
        public string MaterialSearchText
        {
            get { return _MaterialSearchText; }
            set
            {
                if (_MaterialSearchText != value)
                {
                    _MaterialSearchText = value;
                    OnPropertyChanged();
                }
            }
        }

        private const string IsIntermediateFilterConst = "IsIntermediateFilter";
        #region IsIntermediate three-state filter
        private ACValueItem _SelectedFilterIsIntermediateType;
        /// <summary>Selected IsIntermediate filter entry (ACValueItem dropdown).</summary>
        [ACPropertySelected(203, nameof(IsIntermediateFilterConst), "en{'Intermediate filter'}de{'Zwischenprodukt-Filter'}")]
        public ACValueItem SelectedFilterIsIntermediateType
        {
            get { return _SelectedFilterIsIntermediateType; }
            set
            {
                if (_SelectedFilterIsIntermediateType != value)
                {
                    _SelectedFilterIsIntermediateType = value;
                    OnPropertyChanged();
                    _MaterialList = null;
                    OnPropertyChanged(nameof(MaterialList));
                }
            }
        }

        private List<ACValueItem> _FilterIsIntermediateTypeList;
        /// <summary>Dropdown source: ACValueListIsIntermediateFilterEnum entries.</summary>
        [ACPropertyList(203, nameof(IsIntermediateFilterConst))]
        public List<ACValueItem> FilterIsIntermediateTypeList
        {
            get
            {
                if (_FilterIsIntermediateTypeList == null)
                    _FilterIsIntermediateTypeList = new ACValueListIsIntermediateFilterEnum();
                return _FilterIsIntermediateTypeList;
            }
        }

        /// <summary>Resolved nullable filter: false / true / null (= all), fed into the manager query.</summary>
        public bool? FilterIsIntermediate
        {
            get
            {
                if (SelectedFilterIsIntermediateType == null)
                    return null;
                switch ((IsIntermediateFilterEnum)(short)SelectedFilterIsIntermediateType.Value)
                {
                    case IsIntermediateFilterEnum.OnlyIntermediates: return true;
                    case IsIntermediateFilterEnum.All: return null;
                    default: return false;
                }
            }
        }
        #endregion

        private List<ProcedureMaterialModel> _MaterialList;
        /// <summary>Material grid: ALL materials matching search + IsIntermediate filter (incl. unflagged).</summary>
        [ACPropertyList(210, nameof(MaterialList), "en{'Materials'}de{'Material'}")]
        public List<ProcedureMaterialModel> MaterialList
        {
            get
            {
                return _MaterialList;
            }
            set
            {
                if (_MaterialList != value)
                {
                    _MaterialList = value;
                    OnPropertyChanged();
                }
            }
        }

        private ProcedureMaterialModel _SelectedMaterial;
        /// <summary>Material row the grid cursor sits on (display only — changes go through bulk commands).</summary>
        [ACPropertySelected(211, nameof(MaterialList), "en{'Selected material'}de{'Ausgewähltes Material'}")]
        public ProcedureMaterialModel SelectedMaterial
        {
            get { return _SelectedMaterial; }
            set
            {
                if (_SelectedMaterial != value)
                {
                    _SelectedMaterial = value;
                    OnPropertyChanged();
                }
            }
        }

        #endregion

        #region Properties -> Tab 1 bulk procedure change

        private const string BulkProcedureConst = "BulkProcedure";
        #region Bulk procedure dropdown
        private ACValueItem _SelectedBulkProcedure;
        /// <summary>Target MRP procedure for the bulk command (source: ACValueListBatchMRPProcedure).</summary>
        [ACPropertySelected(204, nameof(BulkProcedureConst), "en{'Set procedure to'}de{'Verfahren setzen auf'}")]
        public ACValueItem SelectedBulkProcedure
        {
            get { return _SelectedBulkProcedure; }
            set
            {
                if (_SelectedBulkProcedure != value)
                {
                    _SelectedBulkProcedure = value;
                    OnPropertyChanged();
                }
            }
        }

        private List<ACValueItem> _BulkProcedureList;
        /// <summary>Dropdown source: the official MRPProcedure value list (None / RB / CB).</summary>
        [ACPropertyList(204, nameof(BulkProcedureConst))]
        public List<ACValueItem> BulkProcedureList
        {
            get
            {
                if (_BulkProcedureList == null)
                    _BulkProcedureList = new ACValueListBatchMRPProcedure();
                return _BulkProcedureList;
            }
        }
        #endregion

        #endregion

        #region Properties -> Tab 2 / Tab 3 sim orders

        /// <summary>Number of simulated OutOrders to generate.</summary>
        private int _OrdersCount = 10;
        [ACPropertyInfo(220, nameof(OrdersCount), "en{'Orders count'}de{'Anzahl Aufträge'}")]
        public int OrdersCount
        {
            get { return _OrdersCount; }
            set
            {
                if (_OrdersCount != value)
                {
                    _OrdersCount = value;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>Max positions per simulated order.</summary>
        private int _MaxPosPerOrder = 5;
        [ACPropertyInfo(221, nameof(MaxPosPerOrder), "en{'Max positions per order'}de{'Max. Positionen pro Auftrag'}")]
        public int MaxPosPerOrder
        {
            get { return _MaxPosPerOrder; }
            set
            {
                if (_MaxPosPerOrder != value)
                {
                    _MaxPosPerOrder = value;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>When true, every material used in generated orders is flagged RequirementBased.</summary>
        private bool _FlagMaterialsAsRB = true;
        [ACPropertyInfo(222, nameof(FlagMaterialsAsRB), "en{'Flag used materials as RB'}de{'Verwendete Materialien als RB kennzeichnen'}")]
        public bool FlagMaterialsAsRB
        {
            get { return _FlagMaterialsAsRB; }
            set
            {
                if (_FlagMaterialsAsRB != value)
                {
                    _FlagMaterialsAsRB = value;
                    OnPropertyChanged();
                }
            }
        }

        private List<SimOutOrderModel> _SimOutOrderList;
        /// <summary>[MRP-SIM] orders with delivery dates inside the shared period (Cleanup tab grid).</summary>
        [ACPropertyList(230, nameof(SimOutOrderList), "en{'Simulated orders'}de{'Simulierte Aufträge'}")]
        public List<SimOutOrderModel> SimOutOrderList
        {
            get
            {
                if (_SimOutOrderList == null && DatabaseApp != null)
                    _SimOutOrderList = TestDataManager.GetSimOutOrdersInPeriod(DatabaseApp, TestPeriodFrom, TestPeriodTo);
                return _SimOutOrderList;
            }
            set
            {
                if (_SimOutOrderList != value)
                {
                    _SimOutOrderList = value;
                    OnPropertyChanged();
                }
            }
        }

        private SimOutOrderModel _SelectedSimOutOrder;
        /// <summary>Simulated order selected in the grid.</summary>
        [ACPropertySelected(231, nameof(SimOutOrderList), "en{'Selected order'}de{'Ausgewählter Auftrag'}")]
        public SimOutOrderModel SelectedSimOutOrder
        {
            get { return _SelectedSimOutOrder; }
            set
            {
                if (_SelectedSimOutOrder != value)
                {
                    _SelectedSimOutOrder = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(SelectedSimOutOrderPositions));
                }
            }
        }

        /// <summary>Positions of the selected simulated order (detail grid).</summary>
        [ACPropertyList(232, nameof(SelectedSimOutOrderPositions), "en{'Order positions'}de{'Auftragspositionen'}")]
        public List<SimOutOrderPosModel> SelectedSimOutOrderPositions
        {
            get { return SelectedSimOutOrder != null ? SelectedSimOutOrder.Positions : null; }
        }

        private void ResetSimOutOrderList()
        {
            _SimOutOrderList = null;
            OnPropertyChanged(nameof(SimOutOrderList));
        }

        #endregion

        #region Commands -> shared period

        /// <summary>Reloads both grids from the database.</summary>
        [ACMethodCommand(nameof(MaterialList), "en{'Refresh'}de{'Aktualisieren'}", 300)]
        public void RefreshTestLists()
        {
            if (!IsEnabledTestAction())
                return;
            _MaterialList = null;
            OnPropertyChanged(nameof(MaterialList));
            ResetSimOutOrderList();
        }

        /// <summary>Shifts the shared period one week back.</summary>
        [ACMethodCommand(nameof(TestPeriodFrom), "en{'Previous week'}de{'Vorherige Woche'}", 301)]
        public void PeriodPreviousWeek()
        {
            if (!IsEnabledTestAction())
                return;
            TestPeriodFrom = TestPeriodFrom.AddDays(-7);
            TestPeriodTo = TestPeriodTo.AddDays(-7);
        }

        /// <summary>Resets the shared period to Monday-Sunday of the current week.</summary>
        [ACMethodCommand(nameof(TestPeriodFrom), "en{'This week'}de{'Aktuelle Woche'}", 302)]
        public void PeriodThisWeek()
        {
            if (!IsEnabledTestAction())
                return;
            ResetPeriodToThisWeek();
        }

        /// <summary>Shifts the shared period one week forward.</summary>
        [ACMethodCommand(nameof(TestPeriodFrom), "en{'Next week'}de{'Nächste Woche'}", 303)]
        public void PeriodNextWeek()
        {
            if (!IsEnabledTestAction())
                return;
            TestPeriodFrom = TestPeriodFrom.AddDays(7);
            TestPeriodTo = TestPeriodTo.AddDays(7);
        }

        #endregion

        #region Commands -> Tab 1 (Material MRP procedure)

        /// <summary>Re-queries the material grid with the current search / filter settings.</summary>
        [ACMethodCommand(nameof(MaterialList), "en{'Load materials'}de{'Materialien laden'}", 310)]
        public void ReloadMaterialList()
        {
            if (!IsEnabledTestAction())
                return;
            short? mrpProc = null;
            if (SelectedBulkProcedure != null)
            {
                mrpProc = (short)SelectedBulkProcedure.Value;
            }
            _MaterialList = TestDataManager.GetMaterialsForProcedure(DatabaseApp, MaterialSearchText, FilterIsIntermediate, IsMaterialInOutOrder, mrpProc);
            OnPropertyChanged(nameof(MaterialList));
        }

        /// <summary>
        /// Bulk command: sets the MRPProcedureIndex chosen in the bulk dropdown on every
        /// CHECKED row of the material grid (one Question dialog, one save).
        /// </summary>
        [ACMethodCommand(nameof(SelectedBulkProcedure), "en{'Apply procedure to selected'}de{'Verfahren auf Ausgewählte anwenden'}", 311)]
        public async void SetProcedureSelected()
        {
            if (!IsEnabledSetProcedureSelected())
                return;
            short procedure = (short)SelectedBulkProcedure.Value;
            List<Material> materials = SelectedMaterialEntities();
            if (materials.Count == 0)
            {
                MsgWithDetails warn = new MsgWithDetails();
                warn.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Warning, Message = "No materials checked in the grid." });
                await Messages.MsgAsync(warn);
                return;
            }
            Global.MsgResult result = await Messages.QuestionAsync(this, "Question50120", Global.MsgResult.Yes, false,
                string.Format("procedure {0} on {1} selected materials", procedure, materials.Count));
            if (result != Global.MsgResult.Yes)
                return;
            MsgWithDetails msg = TestDataManager.SetMaterialProcedureBulk(DatabaseApp, materials, procedure);
            await Messages.MsgAsync(msg);
            if (msg.IsSucceded())
            {
                _MaterialList = null;
                OnPropertyChanged(nameof(MaterialList));
            }
        }

        public bool IsEnabledSetProcedureSelected()
        {
            return !BackgroundWorker.IsBusy && SelectedBulkProcedure != null && MaterialList != null && MaterialList.Any(c => c.IsSelected);
        }

        /// <summary>Resolves the checked rows to tracked Material entities for the manager calls.</summary>
        private List<Material> SelectedMaterialEntities()
        {
            if (MaterialList == null)
                return new List<Material>();
            List<Guid> materialIDs = MaterialList.Where(c => c.IsSelected).Select(c => c.MaterialID).ToList();
            if (materialIDs.Count == 0)
                return new List<Material>();
            return DatabaseApp.Material.Where(m => materialIDs.Contains(m.MaterialID)).ToList();
        }

        #endregion

        #region Commands -> Tab 2 (Test Sales Orders)

        /// <summary>
        /// Generates a period's set of [MRP-SIM] OutOrders. When rows are CHECKED in the
        /// material grid, only those materials are used; otherwise the RB pool applies.
        /// </summary>
        [ACMethodCommand(nameof(SimOutOrderList), "en{'Generate [MRP-SIM] orders'}de{'[MRP-SIM] Aufträge generieren'}", 320)]
        public Task void GenerateSimOutOrders()
        {
            if (!IsEnabledGenerateSimOutOrders())
                return;
            List<Material> selectedMaterials = SelectedMaterialEntities();
            MsgWithDetails msg = TestDataManager.GenerateTestOutOrders(DatabaseApp, TestPeriodFrom, OrdersCount, MaxPosPerOrder, FlagMaterialsAsRB,
                selectedMaterials.Count > 0 ? selectedMaterials : null);
            await Messages.MsgAsync(msg);
            if (msg.IsSucceded())
                ResetSimOutOrderList();
        }

        public bool IsEnabledGenerateSimOutOrders()
        {
            return !BackgroundWorker.IsBusy && OrdersCount > 0 && TestPeriodFrom >= DateTime.Today.AddDays(-14);
        }

        #endregion

        #region Commands -> Tab 3 (Cleanup)

        /// <summary>Deletes the generated [MRP-SIM] orders with delivery dates inside the shared period.</summary>
        [ACMethodCommand(nameof(SimOutOrderList), "en{'Delete orders of period'}de{'Aufträge des Zeitraums löschen'}", 330)]
        public async void DeleteSimOutOrdersPeriod()
        {
            if (!IsEnabledTestAction())
                return;
            Global.MsgResult result = await Messages.QuestionAsync(this, "Question50120", Global.MsgResult.Yes, false,
                string.Format("[MRP-SIM] orders of period {0:dd.MM.yyyy} - {1:dd.MM.yyyy}", TestPeriodFrom, TestPeriodTo));
            if (result != Global.MsgResult.Yes)
                return;
            MsgWithDetails msg = TestDataManager.DeleteSimOutOrdersInPeriod(DatabaseApp, TestPeriodFrom, TestPeriodTo);
            await Messages.MsgAsync(msg);
            if (msg.IsSucceded())
                ResetSimOutOrderList();
        }

        #endregion

        #region Common guard

        public bool IsEnabledTestAction()
        {
            return !BackgroundWorker.IsBusy;
        }

        #endregion
    }
}
