using gip.core.autocomponent;
using gip.core.datamodel;
using gip.mes.autocomponent;
using gip.mes.datamodel;
using gip.mes.facility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace gip.bso.test
{
    /// <summary>
    /// Test-data BSO for the MRP playground (mrp-playground task 04, P4 — web menu items
    /// MaterialsTest / OutOrders / ProdOrders &amp; cleanup ported to WPF).
    /// Thin orchestrator: every command = one MRPPlanningManager_TestData call + message display.
    /// Designs in DB: Mainlayout (TestMRP + Explorer), TestMRP (content panel).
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
            _TestWeekStart = DateTime.Now.Date;
            return true;
        }

        public override bool ACDeInit(bool deleteACClassTask = false)
        {
            return base.ACDeInit(deleteACClassTask);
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

        #region Properties

        /// <summary>Week the simulated OutOrders are generated for (Monday of the selected week recommended).</summary>
        private DateTime _TestWeekStart;
        [ACPropertyInfo(200, nameof(TestWeekStart), "en{'Test week start'}de{'Testwoche ab'}")]
        public DateTime TestWeekStart
        {
            get { return _TestWeekStart; }
            set
            {
                if (_TestWeekStart != value)
                {
                    _TestWeekStart = value;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>Number of simulated OutOrders to generate.</summary>
        private int _OrdersCount = 10;
        [ACPropertyInfo(201, nameof(OrdersCount), "en{'Orders count'}de{'Anzahl Aufträge'}")]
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
        [ACPropertyInfo(202, nameof(MaxPosPerOrder), "en{'Max positions per order'}de{'Max. Positionen pro Auftrag'}")]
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
        private bool _FlagMaterialsAsRB;
        [ACPropertyInfo(203, nameof(FlagMaterialsAsRB), "en{'Flag used materials as RB'}de{'Verwendete Materialien als RB kennzeichnen'}")]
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

        /// <summary>Optional filter: only materials with this procedure appear in the grid (null = all flagged).</summary>
        private short? _ProcedureFilter;
        [ACPropertyInfo(204, nameof(ProcedureFilter), "en{'Procedure filter'}de{'Verfahrensfilter'}")]
        public short? ProcedureFilter
        {
            get { return _ProcedureFilter; }
            set
            {
                if (_ProcedureFilter != value)
                {
                    _ProcedureFilter = value;
                    _MaterialList = null;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(MaterialList));
                }
            }
        }

        private List<ProcedureMaterialModel> _MaterialList;
        /// <summary>MaterialsTest grid: flagged materials with evidence counts.</summary>
        [ACPropertyInfo(210, nameof(MaterialList), "en{'Materials'}de{'Material'}")]
        public List<ProcedureMaterialModel> MaterialList
        {
            get
            {
                if (_MaterialList == null && DatabaseApp != null)
                    _MaterialList = TestDataManager.GetProcedureMaterials(DatabaseApp, ProcedureFilter);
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
        /// <summary>Material row selected in the MaterialsTest grid.</summary>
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

        private List<SimOutOrderModel> _SimOutOrderList;
        /// <summary>OutOrders grid: generated [MRP-SIM] orders (filtered by TestWeekStart).</summary>
        [ACPropertyInfo(212, nameof(SimOutOrderList), "en{'Simulated orders'}de{'Simulierte Aufträge'}")]
        public List<SimOutOrderModel> SimOutOrderList
        {
            get
            {
                if (_SimOutOrderList == null && DatabaseApp != null)
                    _SimOutOrderList = TestDataManager.GetSimOutOrders(DatabaseApp, TestWeekStart);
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
        /// <summary>Simulated order selected in the OutOrders grid.</summary>
        [ACPropertySelected(213, nameof(SimOutOrderList), "en{'Selected order'}de{'Ausgewählter Auftrag'}")]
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
        [ACPropertyInfo(214, nameof(SelectedSimOutOrderPositions), "en{'Order positions'}de{'Auftragspositionen'}")]
        public List<SimOutOrderPosModel> SelectedSimOutOrderPositions
        {
            get { return SelectedSimOutOrder != null ? SelectedSimOutOrder.Positions : null; }
        }

        #endregion

        #region MessagesTest commands

        /// <summary>Reloads both grids from the database.</summary>
        [ACMethodCommand(nameof(MaterialList), "en{'Refresh'}de{'Aktualisieren'}", 300)]
        public void RefreshTestLists()
        {
            _MaterialList = null;
            _SimOutOrderList = null;
            OnPropertyChanged(nameof(MaterialList));
            OnPropertyChanged(nameof(SimOutOrderList));
        }

        public bool IsEnabledRefreshTestLists()
        {
            return !BackgroundWorker.IsBusy;
        }

        #endregion

        #region MaterialsTest commands

        /// <summary>Sets the selected material's procedure to RB (1).</summary>
        [ACMethodCommand(nameof(SelectedMaterial), "en{'Set RB'}de{'Auf RB setzen'}", 310)]
        public void SetMaterialRB()
        {
            if (!IsEnabledSetMaterial())
                return;
            Material material = DatabaseApp.Material.FirstOrDefault(c => c.MaterialID == SelectedMaterial.MaterialID);
            MsgWithDetails msg = TestDataManager.SetMaterialProcedure(DatabaseApp, material, 1);
            Messages.Msg(msg);
            if (msg.IsSucceded())
                _MaterialList = null;
            OnPropertyChanged(nameof(MaterialList));
        }

        /// <summary>Sets the selected material's procedure to CB (2).</summary>
        [ACMethodCommand(nameof(SelectedMaterial), "en{'Set CB'}de{'Auf CB setzen'}", 311)]
        public void SetMaterialCB()
        {
            if (!IsEnabledSetMaterial())
                return;
            Material material = DatabaseApp.Material.FirstOrDefault(c => c.MaterialID == SelectedMaterial.MaterialID);
            MsgWithDetails msg = TestDataManager.SetMaterialProcedure(DatabaseApp, material, 2);
            Messages.Msg(msg);
            if (msg.IsSucceded())
                _MaterialList = null;
            OnPropertyChanged(nameof(MaterialList));
        }

        /// <summary>Clears the selected material's procedure (0 = out of planning).</summary>
        [ACMethodCommand(nameof(SelectedMaterial), "en{'Clear'}de{'Zurücksetzen'}", 312)]
        public void ClearMaterial()
        {
            if (!IsEnabledSetMaterial())
                return;
            Material material = DatabaseApp.Material.FirstOrDefault(c => c.MaterialID == SelectedMaterial.MaterialID);
            MsgWithDetails msg = TestDataManager.SetMaterialProcedure(DatabaseApp, material, 0);
            Messages.Msg(msg);
            if (msg.IsSucceded())
                _MaterialList = null;
            OnPropertyChanged(nameof(MaterialList));
        }

        public bool IsEnabledSetMaterial()
        {
            return !BackgroundWorker.IsBusy && SelectedMaterial != null;
        }

        /// <summary>Flags every material sold in the test week as RB (bulk variant).</summary>
        [ACMethodCommand(nameof(TestWeekStart), "en{'Flag RB by week'}de{'RB nach Woche kennzeichnen'}", 313)]
        public void FlagRBByWeek()
        {
            if (!IsEnabledTestAction())
                return;
            MsgWithDetails msg = TestDataManager.SetMaterialProcedureByDeliveryRange(DatabaseApp, TestWeekStart, TestWeekStart.AddDays(7), 1);
            Messages.Msg(msg);
            if (msg.IsSucceded())
                _MaterialList = null;
            OnPropertyChanged(nameof(MaterialList));
        }

        /// <summary>Resets ALL materials to procedure None (destructive for the curated set).</summary>
        [ACMethodCommand(nameof(MaterialList), "en{'Reset all to None'}de{'Alle auf None zurücksetzen'}", 314)]
        public void ResetAllMaterials()
        {
            if (!IsEnabledTestAction())
                return;
            Global.MsgResult result = Messages.Question(this, "Question50120", Global.MsgResult.Yes, false, "all materials");
            if (result != Global.MsgResult.Yes)
                return;
            MsgWithDetails msg = TestDataManager.ResetAllMaterialsToNone();
            Messages.Msg(msg);
            if (msg.IsSucceded())
                _MaterialList = null;
            OnPropertyChanged(nameof(MaterialList));
        }

        public bool IsEnabledTestAction()
        {
            return !BackgroundWorker.IsBusy;
        }

        #endregion

        #region OutOrders commands

        /// <summary>Generates a week's set of [MRP-SIM] OutOrders.</summary>
        [ACMethodCommand(nameof(SimOutOrderList), "en{'Generate [MRP-SIM] orders'}de{'[MRP-SIM] Aufträge generieren'}", 320)]
        public void GenerateSimOutOrders()
        {
            if (!IsEnabledGenerateSimOutOrders())
                return;
            MsgWithDetails msg = TestDataManager.GenerateTestOutOrders(DatabaseApp, TestWeekStart, OrdersCount, MaxPosPerOrder, FlagMaterialsAsRB, null);
            Messages.Msg(msg);
            if (msg.IsSucceded())
            {
                _SimOutOrderList = null;
                OnPropertyChanged(nameof(SimOutOrderList));
            }
        }

        public bool IsEnabledGenerateSimOutOrders()
        {
            return !BackgroundWorker.IsBusy && OrdersCount > 0 && TestWeekStart >= DateTime.Today.AddDays(-14);
        }

        /// <summary>Deletes the generated [MRP-SIM] orders of the selected week.</summary>
        [ACMethodCommand(nameof(SimOutOrderList), "en{'Delete week's orders'}de{'Aufträge der Woche löschen'}", 321)]
        public void DeleteSimOutOrdersWeek()
        {
            if (!IsEnabledTestAction())
                return;
            Global.MsgResult result = Messages.Question(this, "Question50120", Global.MsgResult.Yes, false, TestWeekStart.ToString("dd.MM.yyyy"));
            if (result != Global.MsgResult.Yes)
                return;
            MsgWithDetails msg = TestDataManager.DeleteSimOutOrders(DatabaseApp, TestWeekStart);
            Messages.Msg(msg);
            if (msg.IsSucceded())
            {
                _SimOutOrderList = null;
                OnPropertyChanged(nameof(SimOutOrderList));
            }
        }

        #endregion

        #region ProdOrders & cleanup commands

        /// <summary>Sets TargetDeliveryDate inside the test week for open ProdOrder partslists with NULL dates.</summary>
        [ACMethodCommand(nameof(TestWeekStart), "en{'Set open ProdOrder dates'}de{'Offene FA-Termine setzen'}", 330)]
        public void EnsureOpenProdOrderDates()
        {
            if (!IsEnabledTestAction())
                return;
            MsgWithDetails msg = TestDataManager.EnsureOpenProdOrderDates(DatabaseApp, TestWeekStart);
            Messages.Msg(msg);
        }

        /// <summary>Full simulation rollback: deletes [MRP-SIM] orders + ALL planning records.</summary>
        [ACMethodCommand(nameof(TestWeekStart), "en{'Cleanup simulation'}de{'Simulation bereinigen'}", 331)]
        public void CleanupSimulation()
        {
            if (!IsEnabledTestAction())
                return;
            Global.MsgResult result = Messages.Question(this, "Question50120", Global.MsgResult.Yes, false, "simulation data");
            if (result != Global.MsgResult.Yes)
                return;
            MsgWithDetails msg = TestDataManager.CleanupSimulation(DatabaseApp);
            Messages.Msg(msg);
            if (msg.IsSucceded())
            {
                _SimOutOrderList = null;
                OnPropertyChanged(nameof(SimOutOrderList));
            }
        }

        #endregion
    }
}
