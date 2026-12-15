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
        public async void WorkflowCreatePlanning()
        {
            if (!IsEnabledWorkflowCreatePlanning())
                return;

            MsgWithDetails msg = PlanningMRManager.CreatePlanningMR(DatabaseApp, WorkflowSuggestedName(), PlanningHorizonFrom.Date, PlanningHorizonTo.Date, "workflow");
            await Messages.MsgAsync(msg);
            if (!msg.IsSucceded())
                return;

            // reload the nav list and select the new planning
            Search();
            PlanningMR created = DatabaseApp.PlanningMR
                .OrderByDescending(p => p.PlanningMRID)
                .FirstOrDefault();
            if (created != null)
            {
                CurrentPlanningMR = created;
                // enter the wizard on the new plan (phase 0 = PlanDefinition)
                WizardPhase = MRPPlanningPhaseEnum.PlanDefinition;
                ResetWorkflowLists();
            }
            OnPropertyChanged(nameof(PlanningMRList));
        }

        public bool IsEnabledWorkflowCreatePlanning()
        {
            // creating a new planning while another one is being edited makes no sense
            return !BackgroundWorker.IsBusy && WizardPhase == MRPPlanningPhaseEnum.None
                && PlanningHorizonFrom < PlanningHorizonTo;
        }

        /// <summary>
        /// Starts/continues the wizard on the planning selected in the Explorer: syncs the
        /// visible WizardPhase from the plan's current phase and refreshes the step grids.
        /// </summary>
        [ACMethodInfo("WorkflowStartPlanning", "en{'Start planning (wizard)'}de{'Planung starten (Wizard)'}", 200)]
        public async void WorkflowStartPlanning()
        {
            if (!IsEnabledWorkflowStartPlanning())
                return;
            // the row clicked in the Explorer lands in SelectedPlanningMR; make it the current plan
            if (CurrentPlanningMR == null)
                CurrentPlanningMR = SelectedPlanningMR;
            if (CurrentPlanningMR == null)
                return;
            WizardPhase = CurrentPlanningMR.MRPPlanningPhase;
            ResetWorkflowLists();
        }

        /// <summary>Start is available only from the initial screen (no active wizard session) with a plan selected.</summary>
        public bool IsEnabledWorkflowStartPlanning()
        {
            return !BackgroundWorker.IsBusy && WizardPhase == MRPPlanningPhaseEnum.None
                && (CurrentPlanningMR != null || SelectedPlanningMR != null);
        }

        /// <summary>
        /// Stops the wizard editing session (abort): hides the step area (WizardPhase = None)
        /// and clears the step grids. The selected planning stays unchanged in the Explorer.
        /// Unsaved field edits are discarded by the toolbar Undo, saved by the toolbar Save.
        /// </summary>
        [ACMethodInfo("WorkflowStopPlanning", "en{'Stop planning (wizard)'}de{'Planung beenden (Wizard)'}", 202)]
        public async void WorkflowStopPlanning()
        {
            if (!IsEnabledWorkflowStopPlanning())
                return;
            WizardPhase = MRPPlanningPhaseEnum.None;
            ResetWorkflowLists();
        }

        /// <summary>Stop is available only while a wizard session is active (WizardPhase != None).</summary>
        public bool IsEnabledWorkflowStopPlanning()
        {
            return !BackgroundWorker.IsBusy && WizardPhase != MRPPlanningPhaseEnum.None;
        }

        /// <summary>Selects the marked materials (MaterialSelection phase).</summary>
        /// <summary>
        /// Confirms the Define step: persists the edited name/range and advances the plan
        /// PlanDefinition -> MaterialSelection (the wizard's step-1 confirm).
        /// </summary>
        [ACMethodInfo("WorkflowConfirmDefine", "en{'Confirm definition (wizard)'}de{'Definition bestätigen (Wizard)'}", 200)]
        public async void WorkflowConfirmDefine()
        {
            if (!IsEnabledWorkflowStep())
                return;
            MsgWithDetails msg = PlanningMRManager.ConfirmDefinePlanning(DatabaseApp, CurrentPlanningMR,
                CurrentPlanningMR.PlanningName, CurrentPlanningMR.RangeFrom ?? DateTime.Now.Date, CurrentPlanningMR.RangeTo ?? DateTime.Now.Date.AddDays(1));
            await Messages.MsgAsync(msg);
            if (msg.IsSucceded())
                ReloadWorkflowData();
        }

        public bool IsEnabledWorkflowConfirmDefine()
        {
            return IsEnabledWorkflowStep();
        }

        [ACMethodInfo("WorkflowSelectMaterials", "en{'Confirm selection (wizard)'}de{'Auswahl bestätigen (Wizard)'}", 201)]
        public async void WorkflowSelectMaterials()
        {
            if (!IsEnabledWorkflowStep())
                return;

            // collect the marked rows straight from the grid (Selected checkboxes incl. Select-all);
            // the WorkflowSelectedMaterialNos handoff stays as an explicit override when bound
            List<string> materialNos = WorkflowSelectedMaterialNos != null && WorkflowSelectedMaterialNos.Length > 0
                ? WorkflowSelectedMaterialNos.ToList()
                : (WorkflowMaterialList ?? new List<PlanningMRItemStockRow>())
                    .Where(r => r.Selected && r.Material != null)
                    .Select(r => r.Material.MaterialNo)
                    .ToList();
            if (materialNos.Count == 0)
            {
                MsgWithDetails warn = new MsgWithDetails();
                warn.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Warning, Message = "No materials selected." });
                await Messages.MsgAsync(warn);
                return;
            }

            MsgWithDetails msg = PlanningMRManager.SelectMaterials(DatabaseApp, CurrentPlanningMR, materialNos);
            await Messages.MsgAsync(msg);
            if (msg.IsSucceded())
                ReloadWorkflowData();
        }

        public bool IsEnabledWorkflowSelectMaterials()
        {
            return IsEnabledWorkflowStep();
        }

        public bool IsEnabledWorkflowStep()
        {
            return !BackgroundWorker.IsBusy && CurrentPlanningMR != null;
        }

        /// <summary>Confirms consumption estimates (ConsumptionBased phase, skip-path for RB-only).</summary>
        [ACMethodInfo("WorkflowConfirmConsumption", "en{'Confirm consumption (wizard)'}de{'Verbrauch bestätigen (Wizard)'}", 202)]
        public async void WorkflowConfirmConsumption()
        {
            if (!IsEnabledWorkflowStep())
                return;

            System.Collections.Generic.Dictionary<PlanningMRCons, (double Estimated, double Correction)> quantities = WorkflowConsumptionQuantities;
            MsgWithDetails msg = PlanningMRManager.ConfirmConsumption(DatabaseApp, CurrentPlanningMR, quantities);
            await Messages.MsgAsync(msg);
            if (msg.IsSucceded())
                ReloadWorkflowData();
        }

        public bool IsEnabledWorkflowConfirmConsumption()
        {
            return IsEnabledWorkflowStep();
        }

        /// <summary>Confirms the marked demand rows (RequirementBased phase).</summary>
        [ACMethodInfo("WorkflowConfirmRequirements", "en{'Confirm requirements (wizard)'}de{'Bedarf bestätigen (Wizard)'}", 203)]
        public async void WorkflowConfirmRequirements()
        {
            if (!IsEnabledWorkflowStep())
                return;

            // collect the rows marked in the grid and hand the typed payloads back to the BL
            System.Collections.Generic.List<PlanningMRItem<PlanningMRRequirements>> confirmed =
                WorkflowRequirementsList.Where(r => r.Selected && r.Material != null && r.Requirements != null)
                    .Select(r => new PlanningMRItem<PlanningMRRequirements>
                    {
                        ConsumptionDate = r.ConsumptionDate,
                        Material = r.Material,
                        Selected = true,
                        OpenPosCount = r.OpenPosCount,
                        OpenPosInPeriodCount = r.OpenPosInPeriodCount,
                        Item = r.Requirements
                    }).ToList();
            MsgWithDetails msg = PlanningMRManager.ConfirmRequirements(DatabaseApp, CurrentPlanningMR, confirmed);
            await Messages.MsgAsync(msg);
            if (msg.IsSucceded())
                ReloadWorkflowData();
        }

        public bool IsEnabledWorkflowConfirmRequirements()
        {
            return IsEnabledWorkflowStep();
        }

        /// <summary>
        /// Confirms production fulfillment — runs the whole BOM cascade (B1 sub-partslists,
        /// B2 deferred sub-orders, quantity merge) with ONE click (FulfillmentProduction phase).
        /// </summary>
        [ACMethodInfo("WorkflowConfirmProduction", "en{'Confirm production orders (wizard)'}de{'Fertigungsaufträge bestätigen (Wizard)'}", 204)]
        public async void WorkflowConfirmProduction()
        {
            if (!IsEnabledWorkflowStep())
                return;

            // apply the recipes chosen in the grid combo (row.SelectedPartslist -> cons.DefaultPartslist)
            if (WorkflowProductionList != null)
            {
                foreach (PlanningMRItemQuantityRow row in WorkflowProductionList)
                {
                    if (row?.Material == null || row.SelectedPartslist == null)
                        continue;
                    PlanningMRCons cons = CurrentPlanningMR.PlanningMRCons_PlanningMR
                        .FirstOrDefault(c => c.MaterialID == row.Material.MaterialID && c.ConsumptionDate == row.ConsumptionDate);
                    if (cons != null && cons.DefaultPartslist != row.SelectedPartslist)
                        cons.DefaultPartslist = row.SelectedPartslist;
                }
            }

            MsgWithDetails msg = PlanningMRManager.ConfirmProductionFulfillment(DatabaseApp, CurrentPlanningMR, ProdOrderManager);
            await Messages.MsgAsync(msg);
            if (msg.IsSucceded())
                ReloadWorkflowData();
        }

        public bool IsEnabledWorkflowConfirmProduction()
        {
            return IsEnabledWorkflowStep();
        }

        /// <summary>Confirms purchase fulfillment — one InOrder for all purchasable materials (FulfillmentInOrder phase).</summary>
        [ACMethodInfo("WorkflowConfirmPurchase", "en{'Confirm purchase order (wizard)'}de{'Bestellung bestätigen (Wizard)'}", 205)]
        public async void WorkflowConfirmPurchase()
        {
            if (!IsEnabledWorkflowStep())
                return;

            MsgWithDetails msg = PlanningMRManager.ConfirmPurchaseFulfillment(DatabaseApp, CurrentPlanningMR);
            await Messages.MsgAsync(msg);
            if (msg.IsSucceded())
                ReloadWorkflowData();
        }

        public bool IsEnabledWorkflowConfirmPurchase()
        {
            return IsEnabledWorkflowStep();
        }

        /// <summary>Activates the planning — publishes all proposals (Finished phase).</summary>
        [ACMethodInfo("WorkflowActivatePlanning", "en{'Activate planning (wizard)'}de{'Planung aktivieren (Wizard)'}", 206)]
        public async void WorkflowActivatePlanning()
        {
            if (!IsEnabledWorkflowStep())
                return;

            Global.MsgResult result = await Messages.QuestionAsync(this, "Question50098", Global.MsgResult.Yes, false, CurrentPlanningMR.PlanningMRNo);
            if (result != Global.MsgResult.Yes)
                return;

            MsgWithDetails msg = PlanningMRManager.ActivatePlanning(DatabaseApp, CurrentPlanningMR);
            await Messages.MsgAsync(msg);
            if (msg.IsSucceded())
                ReloadWorkflowData();
        }

        public bool IsEnabledWorkflowActivatePlanning()
        {
            return IsEnabledWorkflowStep();
        }

        /// <summary>Deletes the planning with ALL its generated orders (cascade-safe, incl. BOM sub-orders).</summary>
        [ACMethodInfo("WorkflowDeletePlanning", "en{'Delete planning (wizard)'}de{'Planung löschen (Wizard)'}", 207)]
        public async void WorkflowDeletePlanning()
        {
            if (!IsEnabledWorkflowStep())
                return;

            Global.MsgResult result = await Messages.QuestionAsync(this, "Question50120", Global.MsgResult.Yes, false, CurrentPlanningMR.PlanningMRNo);
            if (result != Global.MsgResult.Yes)
                return;

            MsgWithDetails msg = PlanningMRManager.DeletePlanningMRWithOrders(DatabaseApp, CurrentPlanningMR);
            await Messages.MsgAsync(msg);
            if (msg.IsSucceded())
            {
                CurrentPlanningMR = null;
                Search();
            }
        }

        public bool IsEnabledWorkflowDeletePlanning()
        {
            return IsEnabledWorkflowStep();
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
                : MRPPlanningPhaseEnum.None;
        }

        // ================================================================= Results navigation
        // Opens the generated documents of the planning in their standard dialogs
        // (pattern: BSOMaterialPreparation.ShowInOrder / BSOTandTFastView.NavigateToProdOrder).

        /// <summary>Opens the selected generated production order (partslist) in the standard order dialog.</summary>
        [ACMethodInteraction(nameof(WorkflowShowProdOrder), "en{'Show production order'}de{'Produktionsauftrag anzeigen'}", 210, false, nameof(SelectedWorkflowProdOrder))]
        public void WorkflowShowProdOrder()
        {
            if (!IsEnabledWorkflowShowProdOrder())
                return;
            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo();
                info.Entities.Add(new PAOrderInfoEntry(nameof(ProdOrderPartslist),
                    SelectedWorkflowProdOrder.ProdOrderPartslist.ProdOrderPartslistID));
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledWorkflowShowProdOrder()
        {
            return SelectedWorkflowProdOrder != null && SelectedWorkflowProdOrder.ProdOrderPartslist != null;
        }

        /// <summary>Opens the selected generated purchase order in the standard order dialog.</summary>
        [ACMethodInteraction(nameof(WorkflowShowInOrder), "en{'Show purchase order'}de{'Bestellung anzeigen'}", 211, false, nameof(SelectedWorkflowInOrder))]
        public void WorkflowShowInOrder()
        {
            if (!IsEnabledWorkflowShowInOrder())
                return;
            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo();
                info.Entities.Add(new PAOrderInfoEntry(nameof(InOrder),
                    SelectedWorkflowInOrder.InOrder.InOrderID));
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledWorkflowShowInOrder()
        {
            return SelectedWorkflowInOrder != null && SelectedWorkflowInOrder.InOrder != null;
        }

        // ================================================================= Wizard phase (design visibility)
        // View-model mirror of CurrentPlanningMR.MRPPlanningPhase, used by the WorkflowStepArea
        // design with ObjectEqualsVisbilityConverter (same pattern as BSOBatchPlanScheduler.WizardPhase).
        private MRPPlanningPhaseEnum _WizardPhase = MRPPlanningPhaseEnum.None;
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

        /// <summary>
        /// Required quantity for the fulfillment grids: sums the demand deltas of the confirmed
        /// demand rows (OutOrderPos / ProdOrderPartslistPos DifferenceQuantityUOM). Falls back to
        /// the legacy formula |RequiredQuantityUOM| + EstimatedQuantityUOM when the cons has no
        /// demand rows yet (legacy-calculated cons). The legacy cons fields alone stay 0 in the
        /// wizard flow because only the legacy calculation writes them.
        /// </summary>
        private double GetRequiredQuantity(PlanningMRCons cons)
        {
            double demandSum = 0;
            foreach (PlanningMRPos pos in cons.PlanningMRPos_PlanningMRCons)
            {
                if (pos.OutOrderPos != null)
                    demandSum += Math.Abs(pos.OutOrderPos.DifferenceQuantityUOM);
                else if (pos.ProdOrderPartslistPos != null)
                    demandSum += Math.Abs(pos.ProdOrderPartslistPos.DifferenceQuantityUOM);
            }
            if (demandSum > 0)
                return demandSum;
            return Math.Abs(cons.RequiredQuantityUOM) + cons.EstimatedQuantityUOM;
        }

        // ================================================================= Workflow list properties
        // Read models for the wizard grids. Each loads on demand (getter queries via the
        // manager read methods) and raises PropertyChanged on explicit refresh so the
        // grids follow the current phase's data.

        private bool _SelectAllMaterials;
        /// <summary>Header checkbox: selects/deselects every material row in the Step 2 grid.</summary>
        [ACPropertyInfo(999, nameof(SelectAllMaterials), "en{'Select all'}de{'Alle auswählen'}")]
        public bool SelectAllMaterials
        {
            get { return _SelectAllMaterials; }
            set
            {
                if (_SelectAllMaterials == value)
                    return;
                _SelectAllMaterials = value;
                if (WorkflowMaterialList != null)
                {
                    foreach (PlanningMRItemStockRow row in WorkflowMaterialList)
                        row.Selected = value;
                }
                OnPropertyChanged();
            }
        }

        private bool _SelectAllRequirements;
        /// <summary>Header checkbox: selects/deselects every demand row in the Step 4 grid.</summary>
        [ACPropertyInfo(999, nameof(SelectAllRequirements), "en{'Select all'}de{'Alle auswählen'}")]
        public bool SelectAllRequirements
        {
            get { return _SelectAllRequirements; }
            set
            {
                if (_SelectAllRequirements == value)
                    return;
                _SelectAllRequirements = value;
                if (WorkflowRequirementsList != null)
                {
                    foreach (PlanningMRItemRequirementsRow row in WorkflowRequirementsList)
                        row.Selected = value;
                }
                OnPropertyChanged();
            }
        }

        private List<PlanningMRItemStockRow> _WorkflowMaterialList;
        /// <summary>Step 2 grid: selectable materials with stock + open OutOrder position counts.</summary>
        [ACPropertyList(999, "WorkflowMaterialList", "en{'Materials'}de{'Material'}")]
        public List<PlanningMRItemStockRow> WorkflowMaterialList
        {
            get
            {
                if (_WorkflowMaterialList == null && CurrentPlanningMR != null)
                    _WorkflowMaterialList = PlanningMRManager.GetSelectableMaterials(DatabaseApp, CurrentPlanningMR)
                        .Select(PlanningMRItemStockRow.From).ToList();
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

        private List<PlanningMRItemRequirementsRow> _WorkflowRequirementsList;
        /// <summary>Step 4 grid: open demand rows for RB materials.</summary>
        [ACPropertyList(999, "WorkflowRequirementsList", "en{'Requirements'}de{'Bedarf'}")]
        public List<PlanningMRItemRequirementsRow> WorkflowRequirementsList
        {
            get
            {
                if (_WorkflowRequirementsList == null && CurrentPlanningMR != null)
                    _WorkflowRequirementsList = PlanningMRManager.CalculateRequirements(DatabaseApp, CurrentPlanningMR)
                        .Select(PlanningMRItemRequirementsRow.From).ToList();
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

        private List<PlanningMRItemQuantityRow> _WorkflowProductionList;
        /// <summary>Step 5 grid: materials to produce (RB cons with enabled recipe).</summary>
        [ACPropertyList(999, "WorkflowProductionList", "en{'Production'}de{'Produktion'}")]
        public List<PlanningMRItemQuantityRow> WorkflowProductionList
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
                        .Select(c => new PlanningMRItemQuantityRow
                        {
                            Material = c.Material,
                            ConsumptionDate = c.ConsumptionDate,
                            Quantity = GetRequiredQuantity(c),
                            SelectedPartslist = c.DefaultPartslist,   // preselected recipe (user can change in the grid combo)
                            PartslistList = GetEnabledRecipes(c.Material.MaterialNo)
                        })
                        .Where(r => r.Quantity > 0)   // only materials with actual demand (web parity)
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

        private List<PlanningMRItemQuantityRow> _WorkflowPurchaseList;
        /// <summary>Step 6 grid: materials to purchase (no enabled recipe).</summary>
        [ACPropertyList(999, "WorkflowPurchaseList", "en{'Purchase'}de{'Bestellung'}")]
        public List<PlanningMRItemQuantityRow> WorkflowPurchaseList
        {
            get
            {
                if (_WorkflowPurchaseList == null && CurrentPlanningMR != null)
                {
                    _WorkflowPurchaseList = CurrentPlanningMR.PlanningMRCons_PlanningMR
                        .Where(c => c.Material != null
                                    && !c.Material.IsIntermediate
                                    && (c.DefaultPartslist == null || !c.DefaultPartslist.IsEnabled)
                                    && (c.Material.Partslist_Material == null || !c.Material.Partslist_Material.Any(pl => pl.IsEnabled && pl.DeleteDate == null)))
                        .Select(c => new PlanningMRItemQuantityRow
                        {
                            Material = c.Material,
                            ConsumptionDate = c.ConsumptionDate,
                            Quantity = GetRequiredQuantity(c)
                        })
                        .Where(r => r.Quantity > 0)   // only materials with actual demand (web parity)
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

        private List<PlanningMRItemProdOrderRow> _WorkflowProdOrderList;
        /// <summary>Results tab: production orders generated by this planning (via PlanningMRProposal).</summary>
        [ACPropertyList(999, "WorkflowProdOrderList", "en{'Production orders'}de{'Produktionsaufträge'}")]
        public List<PlanningMRItemProdOrderRow> WorkflowProdOrderList
        {
            get
            {
                if (_WorkflowProdOrderList == null && CurrentPlanningMR != null)
                {
                    _WorkflowProdOrderList = CurrentPlanningMR.PlanningMRProposal_PlanningMR
                        .Where(p => p.ProdOrderPartslist != null)
                        .Select(p => p.ProdOrderPartslist)
                        .Distinct()
                        .Select(pl => new PlanningMRItemProdOrderRow
                        {
                            Material = pl.Partslist != null ? pl.Partslist.Material : null,
                            OrderNo = pl.ProdOrder != null ? pl.ProdOrder.ProgramNo : "",
                            PartslistNo = pl.Partslist != null ? pl.Partslist.PartslistNo : "",
                            TargetQuantity = pl.TargetQuantity,
                            StartDate = pl.StartDate,
                            StateName = pl.MDProdOrderState != null ? pl.MDProdOrderState.MDProdOrderStateName : "",
                            ProdOrderPartslist = pl
                        })
                        .ToList();
                }
                return _WorkflowProdOrderList;
            }
            set
            {
                if (_WorkflowProdOrderList != value)
                {
                    _WorkflowProdOrderList = value;
                    OnPropertyChanged();
                }
            }
        }

        private List<PlanningMRItemInOrderRow> _WorkflowInOrderList;
        /// <summary>Results tab: purchase orders generated by this planning (via PlanningMRProposal).</summary>
        [ACPropertyList(999, "WorkflowInOrderList", "en{'Purchase orders'}de{'Bestellungen'}")]
        public List<PlanningMRItemInOrderRow> WorkflowInOrderList
        {
            get
            {
                if (_WorkflowInOrderList == null && CurrentPlanningMR != null)
                {
                    _WorkflowInOrderList = CurrentPlanningMR.PlanningMRProposal_PlanningMR
                        .Where(p => p.InOrder != null)
                        .Select(p => p.InOrder)
                        .Distinct()
                        .Select(io => new PlanningMRItemInOrderRow
                        {
                            InOrderNo = io.InOrderNo,
                            Distributor = io.DistributorCompany != null ? io.DistributorCompany.ACCaption : "",
                            TargetDeliveryDate = io.TargetDeliveryDate,
                            PosCount = io.InOrderPos_InOrder.Count(),
                            TotalQuantity = io.InOrderPos_InOrder.Sum(pos => pos.TargetQuantityUOM),
                            StateName = io.MDInOrderState != null ? io.MDInOrderState.MDInOrderStateName : "",
                            InOrder = io
                        })
                        .ToList();
                }
                return _WorkflowInOrderList;
            }
            set
            {
                if (_WorkflowInOrderList != value)
                {
                    _WorkflowInOrderList = value;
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
        // Paired ACPropertySelected properties for every workflow grid (grid binds SelectedXxx,
        // the list resolves via the shared ACPropertyList group name — BSOBatchPlanScheduler pattern).

        private PlanningMRItemStockRow _SelectedWorkflowMaterial;
        /// <summary>Selected row of WorkflowMaterialList.</summary>
        [ACPropertySelected(999, "WorkflowMaterialList", "en{'Materials'}de{'Material'}")]
        public PlanningMRItemStockRow SelectedWorkflowMaterial
        {
            get { return _SelectedWorkflowMaterial; }
            set
            {
                if (_SelectedWorkflowMaterial != value)
                {
                    _SelectedWorkflowMaterial = value;
                    OnPropertyChanged(nameof(SelectedWorkflowMaterial));
                }
            }
        }

        private ConsumptionModel _SelectedWorkflowConsumption;
        /// <summary>Selected row of WorkflowConsumptionList.</summary>
        [ACPropertySelected(999, "WorkflowConsumptionList", "en{'Consumption'}de{'Verbrauch'}")]
        public ConsumptionModel SelectedWorkflowConsumption
        {
            get { return _SelectedWorkflowConsumption; }
            set
            {
                if (_SelectedWorkflowConsumption != value)
                {
                    _SelectedWorkflowConsumption = value;
                    OnPropertyChanged(nameof(SelectedWorkflowConsumption));
                }
            }
        }

        private PlanningMRItemRequirementsRow _SelectedWorkflowRequirements;
        /// <summary>Selected row of WorkflowRequirementsList.</summary>
        [ACPropertySelected(999, "WorkflowRequirementsList", "en{'Requirements'}de{'Bedarf'}")]
        public PlanningMRItemRequirementsRow SelectedWorkflowRequirements
        {
            get { return _SelectedWorkflowRequirements; }
            set
            {
                if (_SelectedWorkflowRequirements != value)
                {
                    _SelectedWorkflowRequirements = value;
                    OnPropertyChanged(nameof(SelectedWorkflowRequirements));
                }
            }
        }

        private PlanningMRItemQuantityRow _SelectedWorkflowProduction;
        /// <summary>Selected row of WorkflowProductionList.</summary>
        [ACPropertySelected(999, "WorkflowProductionList", "en{'Production'}de{'Produktion'}")]
        public PlanningMRItemQuantityRow SelectedWorkflowProduction
        {
            get { return _SelectedWorkflowProduction; }
            set
            {
                if (_SelectedWorkflowProduction != value)
                {
                    _SelectedWorkflowProduction = value;
                    OnPropertyChanged(nameof(SelectedWorkflowProduction));
                }
            }
        }

        private PlanningMRItemQuantityRow _SelectedWorkflowPurchase;
        /// <summary>Selected row of WorkflowPurchaseList.</summary>
        [ACPropertySelected(999, "WorkflowPurchaseList", "en{'Purchase'}de{'Bestellung'}")]
        public PlanningMRItemQuantityRow SelectedWorkflowPurchase
        {
            get { return _SelectedWorkflowPurchase; }
            set
            {
                if (_SelectedWorkflowPurchase != value)
                {
                    _SelectedWorkflowPurchase = value;
                    OnPropertyChanged(nameof(SelectedWorkflowPurchase));
                }
            }
        }

        private PlanningMRPos _SelectedWorkflowTimeline;
        /// <summary>Selected row of WorkflowTimeline.</summary>
        [ACPropertySelected(999, "WorkflowTimeline", "en{'Timeline'}de{'Zeitstrahl'}")]
        public PlanningMRPos SelectedWorkflowTimeline
        {
            get { return _SelectedWorkflowTimeline; }
            set
            {
                if (_SelectedWorkflowTimeline != value)
                {
                    _SelectedWorkflowTimeline = value;
                    OnPropertyChanged(nameof(SelectedWorkflowTimeline));
                }
            }
        }

        private PlanningMRItemProdOrderRow _SelectedWorkflowProdOrder;
        /// <summary>Selected row of WorkflowProdOrderList (results tab).</summary>
        [ACPropertySelected(999, "WorkflowProdOrderList", "en{'Production orders'}de{'Produktionsaufträge'}")]
        public PlanningMRItemProdOrderRow SelectedWorkflowProdOrder
        {
            get { return _SelectedWorkflowProdOrder; }
            set
            {
                if (_SelectedWorkflowProdOrder != value)
                {
                    _SelectedWorkflowProdOrder = value;
                    OnPropertyChanged(nameof(SelectedWorkflowProdOrder));
                }
            }
        }

        private PlanningMRItemInOrderRow _SelectedWorkflowInOrder;
        /// <summary>Selected row of WorkflowInOrderList (results tab).</summary>
        [ACPropertySelected(999, "WorkflowInOrderList", "en{'Purchase orders'}de{'Bestellungen'}")]
        public PlanningMRItemInOrderRow SelectedWorkflowInOrder
        {
            get { return _SelectedWorkflowInOrder; }
            set
            {
                if (_SelectedWorkflowInOrder != value)
                {
                    _SelectedWorkflowInOrder = value;
                    OnPropertyChanged(nameof(SelectedWorkflowInOrder));
                }
            }
        }

        /// <summary>Enabled recipes of a material for the grid combo (mirrors legacy SetDefaultRecipe query: Material + IsEnabled, version DESC).</summary>
        private List<Partslist> GetEnabledRecipes(string materialNo)
        {
            return DatabaseApp.Partslist
                .Where(pl => pl.Material.MaterialNo == materialNo && pl.IsEnabled && pl.DeleteDate == null)
                .OrderByDescending(c => c.PartslistVersion)
                .ToList();
        }

        private void ResetWorkflowLists()
        {
            _WorkflowMaterialList = null;
            _WorkflowConsumptionList = null;
            _WorkflowRequirementsList = null;
            _WorkflowProductionList = null;
            _WorkflowPurchaseList = null;
            _WorkflowTimeline = null;
            _WorkflowProdOrderList = null;
            _WorkflowInOrderList = null;
            SelectedWorkflowMaterial = null;
            SelectedWorkflowConsumption = null;
            SelectedWorkflowRequirements = null;
            SelectedWorkflowProduction = null;
            SelectedWorkflowPurchase = null;
            SelectedWorkflowTimeline = null;
            SelectedWorkflowProdOrder = null;
            SelectedWorkflowInOrder = null;
            OnPropertyChanged(nameof(WorkflowMaterialList));
            OnPropertyChanged(nameof(WorkflowConsumptionList));
            OnPropertyChanged(nameof(WorkflowRequirementsList));
            OnPropertyChanged(nameof(WorkflowProductionList));
            OnPropertyChanged(nameof(WorkflowPurchaseList));
            OnPropertyChanged(nameof(WorkflowTimeline));
            OnPropertyChanged(nameof(WorkflowProdOrderList));
            OnPropertyChanged(nameof(WorkflowInOrderList));
        }
    }
}
