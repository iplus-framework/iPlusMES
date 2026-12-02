using gip.core.autocomponent;
using gip.core.datamodel;
using gip.mes.datamodel;
using gip.mes.facility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace gip.bso.manufacturing
{
    /// <summary>
    /// Workflow PART of <see cref="BSOMRPPlanning"/> — ACMethod commands for the 7-phase
    /// MRP wizard ported from mrp-playground (tasks/04, step 04.02b).
    ///
    /// Design contract (tasks/04-plan.md, Q1): the BSO is a THIN orchestrator —
    /// user action → ONE manager call (MRPPlanningManager_Workflow methods) → bind result.
    /// No step logic lives here; the manager decides what happens in each phase.
    /// The legacy Backward/Forward wizard and ExecuteMRPCalculation remain untouched.
    /// </summary>
    public partial class BSOMRPPlanning
    {
        // ================================================================= Workflow commands

        /// <summary>Creates a planning via the manager workflow (PlanDefinition phase).</summary>
        [ACMethodInfo("WorkflowCreatePlanning", "en{'New planning (wizard)'}de{'Neue Planung (Wizard)'}", 200)]
        public void WorkflowCreatePlanning()
        {
            if (!IsEnabledWorkflowCreatePlanning())
                return;

            MsgWithDetails msg = PlanningMRManager.CreatePlanningMR(DatabaseApp, WorkflowSuggestedName(), PlanningHorizonFrom.Date, PlanningHorizonTo.Date, "workflow");
            Messages.Msg(msg);
            if (!msg.IsSucceded())
                return;

            // reload the nav list and select the new planning
            Search();
            PlanningMR created = DatabaseApp.PlanningMR
                .OrderByDescending(p => p.PlanningMRID)
                .FirstOrDefault();
            if (created != null)
                CurrentPlanningMR = created;
            OnPropertyChanged(nameof(PlanningMRList));
        }

        public bool IsEnabledWorkflowCreatePlanning()
        {
            return !BackgroundWorker.IsBusy && PlanningHorizonFrom < PlanningHorizonTo;
        }

        /// <summary>Selects the marked materials (MaterialSelection phase).</summary>
        [ACMethodInfo("WorkflowSelectMaterials", "en{'Confirm selection (wizard)'}de{'Auswahl bestätigen (Wizard)'}", 201)]
        public void WorkflowSelectMaterials()
        {
            if (!IsEnabledWorkflowStep())
                return;

            // material nos come from the wizard grid (WorkflowMaterialList binding)
            MsgWithDetails msg = PlanningMRManager.SelectMaterials(DatabaseApp, CurrentPlanningMR, WorkflowSelectedMaterialNos.ToList());
            Messages.Msg(msg);
            if (msg.IsSucceded())
                ReloadWorkflowData();
        }

        public bool IsEnabledWorkflowStep()
        {
            return !BackgroundWorker.IsBusy && CurrentPlanningMR != null;
        }

        /// <summary>Confirms consumption estimates (ConsumptionBased phase, skip-path for RB-only).</summary>
        [ACMethodInfo("WorkflowConfirmConsumption", "en{'Confirm consumption (wizard)'}de{'Verbrauch bestätigen (Wizard)'}", 202)]
        public void WorkflowConfirmConsumption()
        {
            if (!IsEnabledWorkflowStep())
                return;

            System.Collections.Generic.Dictionary<PlanningMRCons, (double Estimated, double Correction)> quantities = WorkflowConsumptionQuantities;
            MsgWithDetails msg = PlanningMRManager.ConfirmConsumption(DatabaseApp, CurrentPlanningMR, quantities);
            Messages.Msg(msg);
            if (msg.IsSucceded())
                ReloadWorkflowData();
        }

        /// <summary>Confirms the marked demand rows (RequirementBased phase).</summary>
        [ACMethodInfo("WorkflowConfirmRequirements", "en{'Confirm requirements (wizard)'}de{'Bedarf bestätigen (Wizard)'}", 203)]
        public void WorkflowConfirmRequirements()
        {
            if (!IsEnabledWorkflowStep())
                return;

            System.Collections.Generic.List<PlanningMRItem<PlanningMRRequirements>> confirmed = WorkflowConfirmedRequirements;
            MsgWithDetails msg = PlanningMRManager.ConfirmRequirements(DatabaseApp, CurrentPlanningMR, confirmed);
            Messages.Msg(msg);
            if (msg.IsSucceded())
                ReloadWorkflowData();
        }

        /// <summary>
        /// Confirms production fulfillment — runs the whole BOM cascade (B1 sub-partslists,
        /// B2 deferred sub-orders, quantity merge) with ONE click (FulfillmentProduction phase).
        /// </summary>
        [ACMethodInfo("WorkflowConfirmProduction", "en{'Confirm production orders (wizard)'}de{'Fertigungsaufträge bestätigen (Wizard)'}", 204)]
        public void WorkflowConfirmProduction()
        {
            if (!IsEnabledWorkflowStep())
                return;

            MsgWithDetails msg = PlanningMRManager.ConfirmProductionFulfillment(DatabaseApp, CurrentPlanningMR, ProdOrderManager);
            Messages.Msg(msg);
            if (msg.IsSucceded())
                ReloadWorkflowData();
        }

        /// <summary>Confirms purchase fulfillment — one InOrder for all purchasable materials (FulfillmentInOrder phase).</summary>
        [ACMethodInfo("WorkflowConfirmPurchase", "en{'Confirm purchase order (wizard)'}de{'Bestellung bestätigen (Wizard)'}", 205)]
        public void WorkflowConfirmPurchase()
        {
            if (!IsEnabledWorkflowStep())
                return;

            MsgWithDetails msg = PlanningMRManager.ConfirmPurchaseFulfillment(DatabaseApp, CurrentPlanningMR);
            Messages.Msg(msg);
            if (msg.IsSucceded())
                ReloadWorkflowData();
        }

        /// <summary>Activates the planning — publishes all proposals (Finished phase).</summary>
        [ACMethodInfo("WorkflowActivatePlanning", "en{'Activate planning (wizard)'}de{'Planung aktivieren (Wizard)'}", 206)]
        public void WorkflowActivatePlanning()
        {
            if (!IsEnabledWorkflowStep())
                return;

            Global.MsgResult result = Messages.Question(this, "Question50098", Global.MsgResult.Yes, false, CurrentPlanningMR.PlanningMRNo);
            if (result != Global.MsgResult.Yes)
                return;

            MsgWithDetails msg = PlanningMRManager.ActivatePlanning(DatabaseApp, CurrentPlanningMR);
            Messages.Msg(msg);
            if (msg.IsSucceded())
                ReloadWorkflowData();
        }

        /// <summary>Deletes the planning with ALL its generated orders (cascade-safe, incl. BOM sub-orders).</summary>
        [ACMethodInfo("WorkflowDeletePlanning", "en{'Delete planning (wizard)'}de{'Planung löschen (Wizard)'}", 207)]
        public void WorkflowDeletePlanning()
        {
            if (!IsEnabledWorkflowStep())
                return;

            Global.MsgResult result = Messages.Question(this, "Question50120", Global.MsgResult.Yes, false, CurrentPlanningMR.PlanningMRNo);
            if (result != Global.MsgResult.Yes)
                return;

            MsgWithDetails msg = PlanningMRManager.DeletePlanningMRWithOrders(DatabaseApp, CurrentPlanningMR);
            Messages.Msg(msg);
            if (msg.IsSucceded())
            {
                CurrentPlanningMR = null;
                Search();
            }
        }

        // ================================================================= Workflow helpers

        /// <summary>Suggested planning name from the horizon: "Planning dd.MM-dd.MM.yyyy".</summary>
        private string WorkflowSuggestedName()
        {
            return $"Planning {PlanningHorizonFrom:dd.MM}-{PlanningHorizonTo:dd.MM.yyyy}";
        }

        /// <summary>
        /// Material numbers marked in the wizard grid. The XAML binds a bool flag on the
        /// PlanningMRItem rows (Selected); the BSO collects the marked ones and hands only
        /// the list to the manager — no filtering logic here.
        /// </summary>
        public string[] WorkflowSelectedMaterialNos { get; set; }

        /// <summary>
        /// Consumption quantities edited in the wizard grid, keyed by cons.
        /// Filled by the XAML binding; null/empty dictionary = skip-path (RB-only planning).
        /// </summary>
        public System.Collections.Generic.Dictionary<PlanningMRCons, (double Estimated, double Correction)> WorkflowConsumptionQuantities { get; set; }

        /// <summary>Demand rows marked in the wizard grid (RequirementBased phase).</summary>
        public System.Collections.Generic.List<PlanningMRItem<PlanningMRRequirements>> WorkflowConfirmedRequirements { get; set; }

        /// <summary>Reloads nav list + wizard data after a successful step.</summary>
        private void ReloadWorkflowData()
        {
            AccessPrimary.NavSearch(DatabaseApp);
            OnPropertyChanged(nameof(PlanningMRList));
            LoadPlanningDetails();
            ResetWorkflowLists();
            // Sync the design-visible wizard phase (BSOBatchPlanScheduler.WizardPhase pattern):
            // the WorkflowStepArea design shows only the step matching this phase.
            WizardPhase = CurrentPlanningMR != null
                ? CurrentPlanningMR.MRPPlanningPhase
                : MRPPlanningPhaseEnum.PlanDefinition;
        }

        // ================================================================= Wizard phase (design visibility)
        // View-model mirror of CurrentPlanningMR.MRPPlanningPhase, used by the WorkflowStepArea
        // design with ObjectEqualsVisbilityConverter (same pattern as BSOBatchPlanScheduler.WizardPhase).
        private MRPPlanningPhaseEnum _WizardPhase = MRPPlanningPhaseEnum.PlanDefinition;
        [ACPropertyInfo(999, nameof(WizardPhase), "en{'Wizard phase'}de{'Wizard-Phase'}")]
        public MRPPlanningPhaseEnum WizardPhase
        {
            get { return _WizardPhase; }
            set
            {
                if (_WizardPhase != value)
                {
                    _WizardPhase = value;
                    OnPropertyChanged();
                }
            }
        }

        // ================================================================= Workflow list properties
        // Read models for the wizard grids. Each loads on demand (getter queries via the
        // manager read methods) and raises PropertyChanged on explicit refresh so the
        // grids follow the current phase's data.

        private List<PlanningMRItem<double>> _WorkflowMaterialList;
        /// <summary>Step 2 grid: selectable materials with stock + open OutOrder position counts.</summary>
        [ACPropertyList(999, "WorkflowMaterialList", "en{'Materials'}de{'Material'}")]
        public List<PlanningMRItem<double>> WorkflowMaterialList
        {
            get
            {
                if (_WorkflowMaterialList == null && CurrentPlanningMR != null)
                    _WorkflowMaterialList = PlanningMRManager.GetSelectableMaterials(DatabaseApp, CurrentPlanningMR);
                return _WorkflowMaterialList;
            }
            set
            {
                if (_WorkflowMaterialList != value)
                {
                    _WorkflowMaterialList = value;
                    OnPropertyChanged();
                }
            }
        }

        private List<ConsumptionModel> _WorkflowConsumptionList;
        /// <summary>Step 3 grid: consumption estimates for CB materials.</summary>
        [ACPropertyList(999, "WorkflowConsumptionList", "en{'Consumption'}de{'Verbrauch'}")]
        public List<ConsumptionModel> WorkflowConsumptionList
        {
            get
            {
                if (_WorkflowConsumptionList == null && CurrentPlanningMR != null)
                    _WorkflowConsumptionList = PlanningMRManager.CalculateConsumption(DatabaseApp, CurrentPlanningMR);
                return _WorkflowConsumptionList;
            }
            set
            {
                if (_WorkflowConsumptionList != value)
                {
                    _WorkflowConsumptionList = value;
                    OnPropertyChanged();
                }
            }
        }

        private List<PlanningMRItem<PlanningMRRequirements>> _WorkflowRequirementsList;
        /// <summary>Step 4 grid: open demand rows for RB materials.</summary>
        [ACPropertyList(999, "WorkflowRequirementsList", "en{'Requirements'}de{'Bedarf'}")]
        public List<PlanningMRItem<PlanningMRRequirements>> WorkflowRequirementsList
        {
            get
            {
                if (_WorkflowRequirementsList == null && CurrentPlanningMR != null)
                    _WorkflowRequirementsList = PlanningMRManager.CalculateRequirements(DatabaseApp, CurrentPlanningMR);
                return _WorkflowRequirementsList;
            }
            set
            {
                if (_WorkflowRequirementsList != value)
                {
                    _WorkflowRequirementsList = value;
                    OnPropertyChanged();
                }
            }
        }

        private List<PlanningMRItem<double>> _WorkflowProductionList;
        /// <summary>Step 5 grid: materials to produce (RB cons with enabled recipe).</summary>
        [ACPropertyList(999, "WorkflowProductionList", "en{'Production'}de{'Produktion'}")]
        public List<PlanningMRItem<double>> WorkflowProductionList
        {
            get
            {
                if (_WorkflowProductionList == null && CurrentPlanningMR != null)
                {
                    _WorkflowProductionList = CurrentPlanningMR.PlanningMRCons_PlanningMR
                        .Where(c => c.Material != null
                                    && c.Material.MRPProcedureIndex == (short)MRPProcedure.RequirementBased
                                    && c.DefaultPartslist != null
                                    && c.DefaultPartslist.IsEnabled)
                        .Select(c => new PlanningMRItem<double>
                        {
                            Material = c.Material,
                            ConsumptionDate = c.ConsumptionDate,
                            Item = Math.Abs(c.RequiredQuantityUOM) + c.EstimatedQuantityUOM
                        })
                        .ToList();
                }
                return _WorkflowProductionList;
            }
            set
            {
                if (_WorkflowProductionList != value)
                {
                    _WorkflowProductionList = value;
                    OnPropertyChanged();
                }
            }
        }

        private List<PlanningMRItem<double>> _WorkflowPurchaseList;
        /// <summary>Step 6 grid: materials to purchase (no enabled recipe).</summary>
        [ACPropertyList(999, "WorkflowPurchaseList", "en{'Purchase'}de{'Bestellung'}")]
        public List<PlanningMRItem<double>> WorkflowPurchaseList
        {
            get
            {
                if (_WorkflowPurchaseList == null && CurrentPlanningMR != null)
                {
                    _WorkflowPurchaseList = CurrentPlanningMR.PlanningMRCons_PlanningMR
                        .Where(c => c.Material != null
                                    && c.Material.MRPProcedureIndex == (short)MRPProcedure.RequirementBased
                                    && (c.DefaultPartslist == null || !c.DefaultPartslist.IsEnabled))
                        .Select(c => new PlanningMRItem<double>
                        {
                            Material = c.Material,
                            ConsumptionDate = c.ConsumptionDate,
                            Item = Math.Abs(c.RequiredQuantityUOM) + c.EstimatedQuantityUOM
                        })
                        .ToList();
                }
                return _WorkflowPurchaseList;
            }
            set
            {
                if (_WorkflowPurchaseList != value)
                {
                    _WorkflowPurchaseList = value;
                    OnPropertyChanged();
                }
            }
        }

        private List<PlanningMRPos> _WorkflowTimeline;
        /// <summary>Step 7 grid: full timeline of the planning (read-only).</summary>
        [ACPropertyList(999, "WorkflowTimeline", "en{'Timeline'}de{'Zeitstrahl'}")]
        public List<PlanningMRPos> WorkflowTimeline
        {
            get
            {
                if (_WorkflowTimeline == null && CurrentPlanningMR != null)
                    _WorkflowTimeline = PlanningMRManager.GetTimeline(DatabaseApp, CurrentPlanningMR);
                return _WorkflowTimeline;
            }
            set
            {
                if (_WorkflowTimeline != value)
                {
                    _WorkflowTimeline = value;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>Resets all wizard grids so their getters re-query on next binding.</summary>
        private void ResetWorkflowLists()
        {
            _WorkflowMaterialList = null;
            _WorkflowConsumptionList = null;
            _WorkflowRequirementsList = null;
            _WorkflowProductionList = null;
            _WorkflowPurchaseList = null;
            _WorkflowTimeline = null;
            OnPropertyChanged(nameof(WorkflowMaterialList));
            OnPropertyChanged(nameof(WorkflowConsumptionList));
            OnPropertyChanged(nameof(WorkflowRequirementsList));
            OnPropertyChanged(nameof(WorkflowProductionList));
            OnPropertyChanged(nameof(WorkflowPurchaseList));
            OnPropertyChanged(nameof(WorkflowTimeline));
        }
    }
}
