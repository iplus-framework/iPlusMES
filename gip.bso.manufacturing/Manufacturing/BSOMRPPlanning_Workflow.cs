using gip.core.autocomponent;
using gip.core.datamodel;
using gip.mes.datamodel;
using gip.mes.facility;
using System;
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
        }
    }
}
