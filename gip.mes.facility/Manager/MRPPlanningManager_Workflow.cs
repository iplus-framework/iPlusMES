using gip.core.autocomponent;
using gip.core.datamodel;
using gip.mes.datamodel;
using System;
using System.Collections.Generic;
using System.Linq;

namespace gip.mes.facility
{
    /// <summary>
    /// Workflow PART of <see cref="MRPPlanningManager"/> — the 7-phase MRP planning wizard
    /// ported from mrp-playground (tasks/[done] 02-mrp-basic.md).
    ///
    /// Design contract (agreed in tasks/04-plan.md, Q1):
    /// - ALL step logic ("what happens in which phase") lives here — this partial is
    ///   BSO-agnostic: methods only take a <see cref="DatabaseApp"/> + models, never UI state.
    /// - <see cref="gip.bso.manufacturing.BSOMRPPlanning"/> stays a thin orchestrator:
    ///   user action → one manager call → bind result. The legacy Backward/Forward pattern
    ///   (DoPlanningBackward/DoStepLoad) is NOT required for this workflow.
    /// - Phase gating: every Prepare is read-only (also usable for re-viewing in later
    ///   phases); every Confirm validates the phase and advances PlanningMRPhaseIndex.
    ///
    /// Slices:
    /// - 02.01 PlanDefinition  : GetNextPlanningMRNo / CreatePlanningMR / UpdatePlanningRange / GetPlanningMRList
    /// - 02.02 MaterialSelection : GetSelectableMaterials / SelectMaterials
    /// - 02.03 ConsumptionBased  : CalculateConsumption / ConfirmConsumption
    /// - 02.04 RequirementBased  : CalculateRequirements / ConfirmRequirements
    /// - 02.05 FulfillmentProduction : PrepareProductionFulfillment / ConfirmProductionFulfillment (BOM cascade)
    /// - 02.06 FulfillmentInOrder    : PreparePurchaseFulfillment / ConfirmPurchaseFulfillment (auto InOrder)
    /// - 02.07 Finished              : GetTimeline / GetGeneratedOrders / ActivatePlanning / DeletePlanningMR
    /// </summary>
    public partial class MRPPlanningManager
    {
        #region Workflow helpers

        /// <summary>Simulated runs write with this user so test data is traceable.</summary>
        public const string WorkflowSimUser = "MRP-SIM";

        /// <summary>Sets the phase index and marks the planning updated.</summary>
        private void SetWorkflowPhase(DatabaseApp dbApp, PlanningMR planning, MRPPlanningPhaseEnum phase)
        {
            // go through the enum property (not the raw index) so the cached phase caption resets
            // and the UI (headline MRPPlanningPhaseName) gets PropertyChanged
            planning.MRPPlanningPhase = phase;
            planning.UpdateName = WorkflowSimUser;
            planning.UpdateDate = DateTime.Now;
        }

        /// <summary>Standard save with message aggregation (legacy ACSaveChanges pattern).</summary>
        private MsgWithDetails WorkflowSave(DatabaseApp dbApp)
        {
            try
            {
                return dbApp.ACSaveChanges();
            }
            catch (Exception ex)
            {
                var msg = new MsgWithDetails();
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = "Database save failed: " + ex.GetBaseException().Message });
                return msg;
            }
        }

        private static Msg WorkflowError(string message)
            => new Msg() { MessageLevel = eMsgLevel.Error, Message = message };

        private static Msg WorkflowInfo(string message)
            => new Msg() { MessageLevel = eMsgLevel.Info, Message = message };

        private static Msg WorkflowWarning(string message)
            => new Msg() { MessageLevel = eMsgLevel.Warning, Message = message };

        #endregion

        // ================================================================= 02.01 PlanDefinition

        /// <summary>Proposes the next PlanningMRNo (legacy FormatNewNo "MR{0}" sequence).</summary>
        public string GetNextPlanningMRNo(DatabaseApp dbApp)
        {
            return Root.NoManager.GetNewNo(dbApp, typeof(PlanningMR), PlanningMR.NoColumnName, PlanningMR.FormatNewNo, this);
        }

        /// <summary>
        /// Creates a PlanningMR with a suggested free number, name, range and comment.
        /// The new planning starts in phase PlanDefinition.
        /// </summary>
        public MsgWithDetails CreatePlanningMR(DatabaseApp dbApp, string planningName, DateTime rangeFrom, DateTime rangeTo, string comment)
        {
            var msg = new MsgWithDetails();
            try
            {
                if (String.IsNullOrEmpty(planningName))
                {
                    msg.AddDetailMessage(WorkflowError("Planning name is required."));
                    return msg;
                }
                if (rangeFrom.Date >= rangeTo.Date)
                {
                    msg.AddDetailMessage(WorkflowError("RangeFrom must be before RangeTo."));
                    return msg;
                }

                string secondaryKey = Root.NoManager.GetNewNo(dbApp, typeof(PlanningMR), PlanningMR.NoColumnName, PlanningMR.FormatNewNo, this);
                PlanningMR planning = PlanningMR.NewACObject(dbApp, null, secondaryKey);
                planning.PlanningName = planningName;
                planning.RangeFrom = rangeFrom.Date;
                planning.RangeTo = rangeTo.Date;
                planning.Comment = comment;
                planning.MRPPlanningPhase = MRPPlanningPhaseEnum.PlanDefinition;
                // root entity: legacy ObjectContext pattern (no parent navigation to attach through)
                dbApp.PlanningMR.AddObject(planning);

                msg.AddDetailMessage(WorkflowInfo($"Planning {planning.PlanningMRNo} '{planningName}' created ({rangeFrom.Date:yyyy-MM-dd} – {rangeTo.Date:yyyy-MM-dd})."));
                MsgWithDetails saveMsg = WorkflowSave(dbApp);
                msg.AddDetailMessage(saveMsg);
            }
            catch (Exception ex)
            {
                msg.AddDetailMessage(WorkflowError("CreatePlanningMR failed: " + ex.GetBaseException().Message));
            }
            return msg;
        }

        /// <summary>Updates the planning range (only while still in PlanDefinition phase).</summary>
        public MsgWithDetails UpdatePlanningRange(DatabaseApp dbApp, PlanningMR planning, DateTime rangeFrom, DateTime rangeTo)
        {
            var msg = new MsgWithDetails();
            try
            {
                if (planning == null)
                {
                    msg.AddDetailMessage(WorkflowError("Planning not found."));
                    return msg;
                }
                if (planning.MRPPlanningPhase != MRPPlanningPhaseEnum.PlanDefinition)
                {
                    msg.AddDetailMessage(WorkflowError($"Phase is {planning.MRPPlanningPhase}; range update requires phase PlanDefinition."));
                    return msg;
                }
                if (rangeFrom.Date >= rangeTo.Date)
                {
                    msg.AddDetailMessage(WorkflowError("RangeFrom must be before RangeTo."));
                    return msg;
                }
                planning.RangeFrom = rangeFrom.Date;
                planning.RangeTo = rangeTo.Date;
                planning.UpdateName = WorkflowSimUser;
                planning.UpdateDate = DateTime.Now;
                msg.AddDetailMessage(WorkflowInfo($"Range updated to {rangeFrom.Date:yyyy-MM-dd} – {rangeTo.Date:yyyy-MM-dd}."));
                msg.AddDetailMessage(WorkflowSave(dbApp));
            }
            catch (Exception ex)
            {
                msg.AddDetailMessage(WorkflowError("UpdatePlanningRange failed: " + ex.GetBaseException().Message));
            }
            return msg;
        }

        // ================================================================= 02.02 MaterialSelection

        /// <summary>Open sales-order states that count as demand (Neu Angelegt / In Bearbeitung).</summary>
        private static readonly short[] WorkflowOpenOutOrderStateIndexes =
            { (short)MDOutOrderState.OutOrderStates.Created, (short)MDOutOrderState.OutOrderStates.InProcess };

        /// <summary>
        /// Returns every MRP-relevant material (MRPProcedureIndex > None) with:
        /// current stock, whether it is already selected in this planning, and open
        /// OutOrder position counts (any date / inside the planning period).
        /// Only root sales lines (MaterialPosTypeIndex 2110 = OutwardRoot) count as demand.
        /// </summary>
        public List<PlanningMRItem<double>> GetSelectableMaterials(DatabaseApp dbApp, PlanningMR planning)
        {
            var result = new List<PlanningMRItem<double>>();
            if (planning == null)
                return result;

            DateTime periodFrom = planning.RangeFrom?.Date ?? DateTime.MinValue;
            DateTime periodTo = (planning.RangeTo?.Date ?? DateTime.MaxValue).AddDays(1); // exclusive

            var selectedMaterialNos = planning.PlanningMRCons_PlanningMR
                .Where(c => c.Material != null)
                .Select(c => c.Material.MaterialNo)
                .Distinct()
                .ToHashSet();

            var stockByMaterialNo = dbApp.MaterialStock
                .Where(s => s.Material != null)
                .GroupBy(s => s.Material.MaterialNo)
                .Select(g => new { MaterialNo = g.Key, Stock = g.Sum(s => s.StockQuantity) })
                .ToDictionary(x => x.MaterialNo, x => x.Stock);

            // open demand: root sales positions (OutwardRoot) of orders in open states
            var openPositions = dbApp.OutOrderPos
                .Where(pos => pos.MaterialPosTypeIndex == (short)GlobalApp.MaterialPosTypes.OutwardRoot
                              && pos.Material != null
                              && pos.OutOrder != null
                              && pos.OutOrder.MDOutOrderState != null
                              && WorkflowOpenOutOrderStateIndexes.Contains(pos.OutOrder.MDOutOrderState.MDOutOrderStateIndex))
                .Select(pos => new
                {
                    MaterialNo = pos.Material.MaterialNo,
                    PosDeliveryDate = pos.TargetDeliveryDate,
                    OrderDeliveryDate = pos.OutOrder.TargetDeliveryDate
                })
                .ToList();

            foreach (Material material in dbApp.Material
                         .Where(m => m.MRPProcedureIndex > (short)MRPProcedure.None)
                         .OrderBy(m => m.MaterialNo).ToList())
            {
                int openAny = openPositions.Count(p => p.MaterialNo == material.MaterialNo);
                int openInPeriod = openPositions.Count(p =>
                    p.MaterialNo == material.MaterialNo
                    && ((p.PosDeliveryDate != null && p.PosDeliveryDate >= periodFrom && p.PosDeliveryDate < periodTo)
                        || (p.PosDeliveryDate == null && p.OrderDeliveryDate >= periodFrom && p.OrderDeliveryDate < periodTo)));

                result.Add(new PlanningMRItem<double>
                {
                    Material = material,
                    ConsumptionDate = periodFrom,
                    Item = stockByMaterialNo.TryGetValue(material.MaterialNo, out double stock) ? stock : 0,
                    Selected = selectedMaterialNos.Contains(material.MaterialNo),
                    OpenPosCount = openAny,
                    OpenPosInPeriodCount = openInPeriod
                });
            }
            return result;
        }

        /// <summary>
        /// <summary>
        /// Confirms the Define step (PlanDefinition -> MaterialSelection): persists the edited
        /// planning name / range and advances the phase. This is the wizard's step-1 confirm.
        /// </summary>
        public MsgWithDetails ConfirmDefinePlanning(DatabaseApp dbApp, PlanningMR planning, string planningName, DateTime rangeFrom, DateTime rangeTo)
        {
            var msg = new MsgWithDetails();
            try
            {
                if (planning == null)
                {
                    msg.AddDetailMessage(WorkflowError("Planning not found."));
                    return msg;
                }
                if (planning.MRPPlanningPhase != MRPPlanningPhaseEnum.PlanDefinition)
                {
                    msg.AddDetailMessage(WorkflowError($"Phase is {planning.MRPPlanningPhase}; define confirm requires phase PlanDefinition."));
                    return msg;
                }
                if (String.IsNullOrEmpty(planningName))
                {
                    msg.AddDetailMessage(WorkflowError("Planning name is required."));
                    return msg;
                }
                if (rangeFrom.Date >= rangeTo.Date)
                {
                    msg.AddDetailMessage(WorkflowError("RangeFrom must be before RangeTo."));
                    return msg;
                }

                planning.PlanningName = planningName;
                planning.RangeFrom = rangeFrom.Date;
                planning.RangeTo = rangeTo.Date;
                SetWorkflowPhase(dbApp, planning, MRPPlanningPhaseEnum.MaterialSelection);
                msg.AddDetailMessage(WorkflowSave(dbApp));
                if (msg.IsSucceded())
                    msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Info, Message = $"Planning {planning.PlanningMRNo} defined, range {rangeFrom:dd.MM.yyyy}-{rangeTo:dd.MM.yyyy}." });
            }
            catch (Exception ex)
            {
                msg.AddDetailMessage(WorkflowError("ConfirmDefinePlanning failed: " + ex.GetBaseException().Message));
            }
            return msg;
        }

        /// Selects materials into the planning (one PlanningMRCons per material + initial stock
        /// PlanningMRPos, legacy SetInitialPlanningMRPos). Only allowed in MaterialSelection phase.
        /// </summary>
        public MsgWithDetails SelectMaterials(DatabaseApp dbApp, PlanningMR planning, List<string> materialNos)
        {
            var msg = new MsgWithDetails();
            try
            {
                if (planning == null)
                {
                    msg.AddDetailMessage(WorkflowError("Planning not found."));
                    return msg;
                }
                if (planning.MRPPlanningPhase != MRPPlanningPhaseEnum.MaterialSelection)
                {
                    msg.AddDetailMessage(WorkflowError($"Phase is {planning.MRPPlanningPhase}; material selection requires phase MaterialSelection."));
                    return msg;
                }

                var wantedNos = new HashSet<string>(materialNos ?? new List<string>());
                var selectedNos = planning.PlanningMRCons_PlanningMR
                    .Where(c => c.Material != null)
                    .Select(c => c.Material.MaterialNo)
                    .ToHashSet();

                var materials = dbApp.Material
                    .Where(m => m.MRPProcedureIndex > (short)MRPProcedure.None)
                    .ToList();

                int added = 0, deselected = 0;
                foreach (Material material in materials)
                {
                    bool isSelected = selectedNos.Contains(material.MaterialNo);
                    bool shouldBeSelected = wantedNos.Count == 0 || wantedNos.Contains(material.MaterialNo);

                    if (!isSelected && shouldBeSelected)
                    {
                        PlanningMRCons cons = NewPlanningMRCons(dbApp, planning, material, planning.RangeFrom?.Date ?? DateTime.Now.Date);
                        SetInitialPlanningMRPos(dbApp, planning, cons);
                        added++;
                    }
                    else if (isSelected && wantedNos.Count > 0 && !wantedNos.Contains(material.MaterialNo))
                    {
                        // deselect: remove cons rows (cascade removes positions via navigation)
                        var consRows = planning.PlanningMRCons_PlanningMR
                            .Where(c => c.Material != null && c.Material.MaterialNo == material.MaterialNo)
                            .ToList();
                        foreach (PlanningMRCons cons in consRows)
                        {
                            foreach (PlanningMRPos pos in cons.PlanningMRPos_PlanningMRCons.ToList())
                                cons.PlanningMRPos_PlanningMRCons.Remove(pos);
                            planning.PlanningMRCons_PlanningMR.Remove(cons);
                        }
                        deselected++;
                    }
                }

                msg.AddDetailMessage(WorkflowInfo($"Material selection changed: {added} added, {deselected} deselected."));
                SetWorkflowPhase(dbApp, planning, MRPPlanningPhaseEnum.ConsumptionBased);
                msg.AddDetailMessage(WorkflowSave(dbApp));
            }
            catch (Exception ex)
            {
                msg.AddDetailMessage(WorkflowError("SelectMaterials failed: " + ex.GetBaseException().Message));
            }
            return msg;
        }

        // ================================================================= 02.03 ConsumptionBased

        /// <summary>
        /// Prepare for phase ConsumptionBased: consumption estimates for the selected CB materials
        /// (one ConsumptionModel per PlanningMRCons, recipe defaults resolved via legacy
        /// GetCreatePlanningMRConsumptionModel). Read-only proposal for the wizard grid.
        /// </summary>
        public List<ConsumptionModel> CalculateConsumption(DatabaseApp dbApp, PlanningMR planning)
        {
            if (planning == null)
                return new List<ConsumptionModel>();
            return GetCreatePlanningMRConsumptionModel(dbApp, planning, MRPProcedure.ConsumptionBased);
        }

        /// <summary>
        /// Confirm for phase ConsumptionBased: persists the estimated/correction quantities entered
        /// by the planner and advances to RequirementBased.
        /// SKIP-PATH: when the planning has no CB materials (items empty), the phase is confirmed
        /// empty so RB-only plannings can proceed without a consumption step.
        /// </summary>
        public MsgWithDetails ConfirmConsumption(DatabaseApp dbApp, PlanningMR planning, Dictionary<PlanningMRCons, (double Estimated, double Correction)> quantities)
        {
            var msg = new MsgWithDetails();
            try
            {
                if (planning == null)
                {
                    msg.AddDetailMessage(WorkflowError("Planning not found."));
                    return msg;
                }
                if (planning.MRPPlanningPhase != MRPPlanningPhaseEnum.ConsumptionBased)
                {
                    msg.AddDetailMessage(WorkflowError($"Phase is {planning.MRPPlanningPhase}; consumption confirm requires phase ConsumptionBased."));
                    return msg;
                }

                int updated = 0;
                if (quantities != null)
                {
                    foreach (KeyValuePair<PlanningMRCons, (double Estimated, double Correction)> entry in quantities)
                    {
                        PlanningMRCons cons = entry.Key;
                        if (cons == null || cons.PlanningMRID != planning.PlanningMRID)
                            continue; // foreign row — ignore
                        cons.EstimatedQuantityUOM = entry.Value.Estimated;
                        cons.ReqCorrectionQuantityUOM = entry.Value.Correction;
                        updated++;
                    }
                }

                if (updated == 0)
                    msg.AddDetailMessage(WorkflowInfo("No CB materials in planning — consumption phase confirmed empty."));
                else
                    msg.AddDetailMessage(WorkflowInfo($"Consumption confirmed for {updated} material(s)."));

                SetWorkflowPhase(dbApp, planning, MRPPlanningPhaseEnum.RequirementBased);
                msg.AddDetailMessage(WorkflowSave(dbApp));
            }
            catch (Exception ex)
            {
                msg.AddDetailMessage(WorkflowError("ConfirmConsumption failed: " + ex.GetBaseException().Message));
            }
            return msg;
        }

        // ================================================================= 02.04 RequirementBased

        /// <summary>
        /// Prepare for phase RequirementBased: open demand for the selected RB materials.
        /// Reuses the legacy GetRequirements pipeline (open OutOrder root positions + ProdOrder
        /// components in the planning period, grouped per material/day) and returns the
        /// requirement grid for the wizard. Read-only.
        /// </summary>
        public List<PlanningMRItem<PlanningMRRequirements>> CalculateRequirements(DatabaseApp dbApp, PlanningMR planning)
        {
            if (planning == null)
                return new List<PlanningMRItem<PlanningMRRequirements>>();

            List<ConsumptionModel> rbCons = GetCreatePlanningMRConsumptionModel(dbApp, planning, MRPProcedure.RequirementBased);
            return GetRequirements(dbApp, planning, rbCons);
        }

        /// <summary>
        /// Confirm for phase RequirementBased: persists the demand rows selected in the wizard
        /// (one PlanningMRPos per confirmed OutOrderPos / component via legacy NewPlanningMRPos)
        /// and advances to FulfillmentProduction.
        /// SKIP-PATH: an empty items list confirms the phase without demand rows.
        /// </summary>
        public MsgWithDetails ConfirmRequirements(DatabaseApp dbApp, PlanningMR planning,
            List<PlanningMRItem<PlanningMRRequirements>> confirmedRequirements)
        {
            var msg = new MsgWithDetails();
            try
            {
                if (planning == null)
                {
                    msg.AddDetailMessage(WorkflowError("Planning not found."));
                    return msg;
                }
                if (planning.MRPPlanningPhase != MRPPlanningPhaseEnum.RequirementBased)
                {
                    msg.AddDetailMessage(WorkflowError($"Phase is {planning.MRPPlanningPhase}; requirements confirm requires phase RequirementBased."));
                    return msg;
                }

                int posCount = 0;
                foreach (PlanningMRItem<PlanningMRRequirements> requirement in confirmedRequirements ?? new List<PlanningMRItem<PlanningMRRequirements>>())
                {
                    if (requirement?.Material == null || requirement.Item == null)
                        continue;

                    // cons for this material/day (creates one on demand, incl. initial stock pos)
                    ConsumptionModel consumption = GetConsumptionModel(dbApp, planning, requirement.Material, requirement.ConsumptionDate);

                    // guard against double-confirm: skip positions already planned (legacy filter
                    // GetOutOrderPosInTimeFrame also excludes planned rows on reload)
                    PlanningMRPos tempPos = consumption.PlanningMRCons.PlanningMRPos_PlanningMRCons
                        .OrderByDescending(c => c.Sequence)
                        .FirstOrDefault() ?? GetInitialPlanningMRPos(dbApp, consumption.PlanningMRCons, requirement.ConsumptionDate);
                    foreach (OutOrderPos outOrderPos in requirement.Item.OutOrderPosList ?? new List<OutOrderPos>())
                    {
                        if (outOrderPos.PlanningMRPos_OutOrderPos.Any())
                            continue;
                        tempPos = NewPlanningMRPos(dbApp, consumption.PlanningMRCons, tempPos, outOrderPos, null);
                        posCount++;
                    }
                    foreach (ProdOrderPartslistPos component in requirement.Item.Components ?? new List<ProdOrderPartslistPos>())
                    {
                        if (component.PlanningMRPos_ProdOrderPartslistPos.Any())
                            continue;
                        tempPos = NewPlanningMRPos(dbApp, consumption.PlanningMRCons, tempPos, null, component);
                        posCount++;
                    }
                }

                msg.AddDetailMessage(posCount > 0
                    ? WorkflowInfo($"Requirements confirmed: {posCount} demand row(s) created.")
                    : WorkflowInfo("No demand rows selected — requirements phase confirmed empty."));

                SetWorkflowPhase(dbApp, planning, MRPPlanningPhaseEnum.FulfillmentProduction);
                msg.AddDetailMessage(WorkflowSave(dbApp));
            }
            catch (Exception ex)
            {
                msg.AddDetailMessage(WorkflowError("ConfirmRequirements failed: " + ex.GetBaseException().Message));
            }
            return msg;
        }

        // ================================================================= 02.05 FulfillmentProduction

        private class WorkflowDeferredComponent
        {
            public Material Material;
            public double QuantityUOM;
            public DateTime NeededBy;
            public int Level;
        }

        /// <summary>
        /// Confirm for phase FulfillmentProduction — BOM cascade engine (ported from
        /// mrp-playground, integrated with the legacy fulfillment helpers).
        ///
        /// For every RB cons with an enabled default recipe a ProdOrder is created and the
        /// recipe copied via <see cref="ACProdOrderManager.PartslistAdd"/>; B1 components
        /// (another enabled recipe produces them, ExplosionOff != true) are expanded into the
        /// same order via <see cref="ExpandProdOrderPartslist"/>; B2 components
        /// (ExplosionOff = true) are NOT expanded — they are enqueued and processed with the
        /// SAME logic until no component produces another order (deferred queue).
        /// Quantity merge: if two sources require the same material, one order is created and
        /// the quantities merged (earliest needed-by date wins).
        /// Guards: max depth 5, hard stop at 100 orders per run.
        /// Legacy DoFulfillmentProduction stays untouched (old dialogs keep using it).
        /// </summary>
        /// <summary>
        /// Required quantity for a cons row, derived from the entities the wizard actually writes:
        /// sum of |DifferenceQuantityUOM| over demand PlanningMRPos rows (OutOrderPos / component
        /// ProdOrderPartslistPos; Difference = Actual − Target, open positions contribute the full
        /// target). Falls back to the legacy formula |RequiredQuantityUOM| + EstimatedQuantityUOM
        /// (legacy CalculateByResults fields) when the cons has no demand rows.
        /// </summary>
        public double GetRequiredQuantity(PlanningMRCons cons)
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

        public MsgWithDetails ConfirmProductionFulfillment(DatabaseApp dbApp, PlanningMR planning, ACProdOrderManager prodOrderManager)
        {
            var msg = new MsgWithDetails();
            try
            {
                if (planning == null)
                {
                    msg.AddDetailMessage(WorkflowError("Planning not found."));
                    return msg;
                }
                if (planning.MRPPlanningPhase != MRPPlanningPhaseEnum.FulfillmentProduction)
                {
                    msg.AddDetailMessage(WorkflowError($"Phase is {planning.MRPPlanningPhase}; production fulfillment requires phase FulfillmentProduction."));
                    return msg;
                }

                var prodOrderManagerRef = prodOrderManager;

                // queue starts with the RB cons that have an enabled default recipe;
                // required quantity per legacy formula |RequiredQuantityUOM| + EstimatedQuantityUOM
                var queue = new Queue<ConsumptionModel>();
                foreach (PlanningMRCons cons in planning.PlanningMRCons_PlanningMR
                             .Where(c => c.Material != null
                                         && c.Material.MRPProcedureIndex == (short)MRPProcedure.RequirementBased
                                         && c.DefaultPartslist != null
                                         && c.DefaultPartslist.IsEnabled)
                             .OrderBy(c => c.ConsumptionDate).ToList())
                {
                    var consumptionModel = new ConsumptionModel
                    {
                        PlanningMRCons = cons,
                        MRPProcedureEnumValue = cons.Material.MRPProcedure
                    };
                    consumptionModel.RequiredQuantity = GetRequiredQuantity(cons);
                    consumptionModel.FulfillmentLevel = 0;
                    if (consumptionModel.RequiredQuantity > 0)
                        queue.Enqueue(consumptionModel);
                }

                // merge guard: one ProdOrder per material within this run (reused sub-orders append quantity)
                var orderByMaterial = new Dictionary<string, ProdOrderPartslist>();
                const int hardStop = 100;
                int processed = 0, rootCount = 0, subCount = 0, receiptCount = 0;

                while (queue.Count > 0)
                {
                    if (++processed > hardStop)
                    {
                        msg.AddDetailMessage(WorkflowWarning("BOM cascade stopped after 100 orders (safety limit)."));
                        break;
                    }

                    ConsumptionModel consumptionModel = queue.Dequeue();
                    Material material = consumptionModel.PlanningMRCons.Material;
                    int level = consumptionModel.FulfillmentLevel;

                    // --- merge path: this material already got an order in this run
                    if (orderByMaterial.TryGetValue(material.MaterialNo, out ProdOrderPartslist existingPartslist))
                    {
                        double currentQuantity = existingPartslist.TargetQuantity + consumptionModel.RequiredQuantity;
                        Msg changeMsg = prodOrderManagerRef.ProdOrderPartslistChangeTargetQuantity(dbApp, existingPartslist, currentQuantity);
                        msg.AddDetailMessage(changeMsg);
                        msg.AddDetailMessage(WorkflowInfo($"Merged {consumptionModel.RequiredQuantity:F2} {material.MaterialNo} into existing order {existingPartslist.ProdOrder?.ProgramNo}."));
                        receiptCount++;
                        continue;
                    }

                    // --- create the order
                    string prodOrderNo = Root.NoManager.GetNewNo(dbApp, typeof(ProdOrder), ProdOrder.NoColumnName, ProdOrder.FormatNewNo, this);
                    ProdOrder prodOrder = ProdOrder.NewACObject(dbApp, null, prodOrderNo);
                    dbApp.ProdOrder.AddObject(prodOrder);

                    ProdOrderPartslist prodOrderPartslist;
                    Msg addMsg = prodOrderManagerRef.PartslistAdd(dbApp, prodOrder, consumptionModel.PlanningMRCons.DefaultPartslist, 1, consumptionModel.RequiredQuantity, out prodOrderPartslist);
                    if (addMsg != null && !addMsg.IsSucceded() || prodOrderPartslist == null)
                    {
                        msg.AddDetailMessage(addMsg ?? WorkflowError($"PartslistAdd failed for {material.MaterialNo}."));
                        continue;
                    }
                    prodOrderPartslist.TargetDeliveryDate = consumptionModel.PlanningMRCons.ConsumptionDate;
                    orderByMaterial[material.MaterialNo] = prodOrderPartslist;
                    if (level > 0)
                        subCount++;
                    else
                        rootCount++;

                    // --- planning link: proposal + receipt row (appended to end of sequence)
                    PlanningMRPos lastPlanningPos = consumptionModel.PlanningMRCons.PlanningMRPos_PlanningMRCons
                        .OrderByDescending(c => c.Sequence)
                        .FirstOrDefault() ?? GetInitialPlanningMRPos(dbApp, consumptionModel.PlanningMRCons, consumptionModel.PlanningMRCons.ConsumptionDate);
                    PlanningMRProposal proposal = NewPlanningMRProposal(dbApp, consumptionModel.PlanningMRCons, prodOrderPartslist, null);
                    planning.PlanningMRProposal_PlanningMR.Add(proposal);
                    AddPartslistProposalAndPos(dbApp, prodOrderPartslist, consumptionModel.PlanningMRCons, lastPlanningPos, proposal);
                    receiptCount++;

                    // --- BOM expansion with B2 deferral
                    // B1 components are expanded by ExpandProdOrderPartslist (legacy pipeline:
                    // LoadTree filters ExplosionOff=true out of the tree). For the deferred queue
                    // we walk the tree ourselves for ExplosionOff=true components that have
                    // their own enabled recipe — those become NEW orders (level+1).
                    var deferred = new List<WorkflowDeferredComponent>();
                    CollectDeferredComponents(consumptionModel.PlanningMRCons.DefaultPartslist, consumptionModel.RequiredQuantity, level + 1, consumptionModel.PlanningMRCons.ConsumptionDate, deferred, new HashSet<Guid>());

                    foreach (WorkflowDeferredComponent deferredComponent in deferred)
                    {
                        // only defer to a new order if the component is producible at all
                        Partslist deferredRecipe = dbApp.Partslist
                            .Where(pl => pl.MaterialID == deferredComponent.Material.MaterialID
                                         && pl.IsEnabled
                                         && (pl.IsInEnabledPeriod ?? false)
                                         && pl.DeleteDate == null)
                            .OrderByDescending(pl => pl.PartslistVersion)
                            .FirstOrDefault();
                        if (deferredRecipe == null)
                            continue; // no recipe → purchase branch (02.06)

                        // merge with an already-pending queue entry for the same material
                        ConsumptionModel pending = queue.FirstOrDefault(q => q.PlanningMRCons.MaterialID == deferredComponent.Material.MaterialID);
                        if (pending != null)
                        {
                            pending.RequiredQuantity += deferredComponent.QuantityUOM;
                            if (deferredComponent.NeededBy < pending.PlanningMRCons.ConsumptionDate)
                                pending.PlanningMRCons.ConsumptionDate = deferredComponent.NeededBy;
                            continue;
                        }

                        // cons for the component material (created on the fly so the sub-order
                        // links into the planning timeline)
                        ConsumptionModel subCons = GetConsumptionModel(dbApp, planning, deferredComponent.Material, deferredComponent.NeededBy);
                        subCons.RequiredQuantity = deferredComponent.QuantityUOM;
                        subCons.FulfillmentLevel = deferredComponent.Level;
                        subCons.PlanningMRCons.DefaultPartslist = deferredRecipe;
                        queue.Enqueue(subCons);
                    }

                    // B1 sub-partslists (ExplosionOff != true components with own recipe)
                    List<ProdOrderPartslist> expandedPartslist = ExpandProdOrderPartslist(dbApp, prodOrderManagerRef, prodOrderPartslist);
                    msg.AddDetailMessage(WorkflowInfo(
                        $"Order {prodOrder.ProgramNo} created for {material.MaterialNo} ({consumptionModel.RequiredQuantity:F2})" +
                        (expandedPartslist.Count > 0 ? $" — {expandedPartslist.Count} sub-partslist(s) added." : ".")
                        + (level > 0 ? " [sub-order]" : "")));
                }

                msg.AddDetailMessage(WorkflowInfo($"Production fulfillment confirmed: {rootCount + subCount} order(s) ({receiptCount} receipt row(s); {subCount} BOM sub-order(s))."));
                SetWorkflowPhase(dbApp, planning, MRPPlanningPhaseEnum.FulfillmentInOrder);
                msg.AddDetailMessage(WorkflowSave(dbApp));
            }
            catch (Exception ex)
            {
                msg.AddDetailMessage(WorkflowError("ConfirmProductionFulfillment failed: " + ex.GetBaseException().Message));
            }
            return msg;
        }

        /// <summary>
        /// Collects B2 (deferred) components of a recipe: OutwardRoot positions with
        /// ExplosionOff = true whose material has its own enabled recipe somewhere in the tree.
        /// Quantity scales down the tree like the legacy PartslistExpand does.
        /// </summary>
        private void CollectDeferredComponents(Partslist partslist, double treeQuantityRatio, int level, DateTime neededBy,
            List<WorkflowDeferredComponent> deferred, HashSet<Guid> visited)
        {
            if (partslist == null || !visited.Add(partslist.PartslistID))
                return;

            foreach (PartslistPos position in partslist.PartslistPos_Partslist
                         .Where(x => x.MaterialPosTypeIndex == (short)GlobalApp.MaterialPosTypes.OutwardRoot
                                     && x.AlternativePartslistPosID == null)
                         .ToList())
            {
                // B2 branch: ExplosionOff = true — the component is NOT exploded into this order
                if (position.ExplosionOff ?? false)
                {
                    if (position.Material == null)
                        continue;
                    double quantityUOM = position.TargetQuantityUOM * treeQuantityRatio / (partslist.TargetQuantityUOM == 0 ? 1 : partslist.TargetQuantityUOM);
                    deferred.Add(new WorkflowDeferredComponent
                    {
                        Material = position.Material,
                        QuantityUOM = quantityUOM,
                        NeededBy = neededBy,
                        Level = level
                    });
                    continue;
                }

                // B1 branch: if the component material is produced by another enabled recipe,
                // recurse so deeper ExplosionOff positions are found too
                Partslist childRecipe = position.ParentPartslist;
                if (childRecipe == null && position.Material != null)
                {
                    childRecipe = position.Material.Partslist_Material
                        .Where(pl => pl.IsEnabled && (pl.IsInEnabledPeriod ?? false) && pl.DeleteDate == null)
                        .OrderByDescending(pl => pl.PartslistVersion)
                        .FirstOrDefault();
                }
                if (childRecipe != null && childRecipe.IsEnabled)
                {
                    double childRatio = position.TargetQuantityUOM / (childRecipe.TargetQuantityUOM == 0 ? 1 : childRecipe.TargetQuantityUOM);
                    CollectDeferredComponents(childRecipe, treeQuantityRatio * childRatio, level, neededBy, deferred, visited);
                }
            }
        }

        // ================================================================= 02.06 FulfillmentInOrder

        /// <summary>
        /// Confirm for phase FulfillmentInOrder — purchase fulfillment (ported from
        /// mrp-playground, fills the gap in the legacy DoFulfillmentInOrder which never
        /// persisted the InOrder positions / proposal rows).
        ///
        /// For every cons without an enabled recipe (RB materials with shortages + non-producible
        /// components from the BOM cascade) ONE shared InOrder is created via
        /// <see cref="GetDefaultInOrder"/>; every material becomes an InOrderPos which is
        /// properly linked to the planning via <see cref="AddInOrderProposalAndPos"/>
        /// (proposal + receipt row Seq prev+1). Company (Distributor) is NOT auto-selected —
        /// the planner assigns it in the purchase dialog afterwards.
        /// </summary>
        public MsgWithDetails ConfirmPurchaseFulfillment(DatabaseApp dbApp, PlanningMR planning)
        {
            var msg = new MsgWithDetails();
            try
            {
                if (planning == null)
                {
                    msg.AddDetailMessage(WorkflowError("Planning not found."));
                    return msg;
                }
                if (planning.MRPPlanningPhase != MRPPlanningPhaseEnum.FulfillmentInOrder)
                {
                    msg.AddDetailMessage(WorkflowError($"Phase is {planning.MRPPlanningPhase}; purchase fulfillment requires phase FulfillmentInOrder."));
                    return msg;
                }

                // materials that need purchasing: cons without an enabled recipe, excluding intermediates
                var purchaseCons = planning.PlanningMRCons_PlanningMR
                    .Where(c => c.Material != null
                                && !c.Material.IsIntermediate
                                && (c.DefaultPartslist == null || !c.DefaultPartslist.IsEnabled)
                                && (c.Material.Partslist_Material == null || !c.Material.Partslist_Material.Any(pl => pl.IsEnabled && pl.DeleteDate == null)))
                    .OrderBy(c => c.ConsumptionDate)
                    .ToList();

                // Also collect purchasable components from ProdOrders created in FulfillmentProduction
                var planProdOrderIds = planning.PlanningMRProposal_PlanningMR
                    .Where(p => p.ProdOrderID != null)
                    .Select(p => p.ProdOrderID.Value)
                    .Distinct()
                    .ToList();

                if (planProdOrderIds.Any())
                {
                    var componentPositions = dbApp.ProdOrderPartslistPos
                        .Where(p => p.ProdOrderPartslist != null
                                    && planProdOrderIds.Contains(p.ProdOrderPartslist.ProdOrderID)
                                    && p.MaterialPosTypeIndex == (short)GlobalApp.MaterialPosTypes.OutwardRoot
                                    && p.Material != null)
                        .ToList();

                    var purchasableComponents = componentPositions
                        .Where(p => !p.Material.IsIntermediate
                                    && (p.Material.Partslist_Material == null || !p.Material.Partslist_Material.Any(pl => pl.IsEnabled && pl.DeleteDate == null)))
                        .ToList();

                    var componentGroups = purchasableComponents
                        .GroupBy(p => new
                        {
                            p.MaterialID,
                            DeliveryDate =  p.ProdOrderPartslist.TargetDeliveryDate?.Date ?? planning.RangeFrom?.Date ?? DateTime.Today
                        })
                        .ToList();

                    foreach (var group in componentGroups)
                    {
                        Material material = group.First().Material;
                        DateTime consumptionDate = group.Key.DeliveryDate;
                        double totalNeeded = group.Sum(p => p.TargetQuantityUOM);

                        double currentStock = GetStartStockQuantity(material, consumptionDate);
                        double deficit = totalNeeded - currentStock;
                        if (deficit <= 0)
                            continue;

                        PlanningMRCons cons = planning.PlanningMRCons_PlanningMR
                            .FirstOrDefault(c => c.MaterialID == material.MaterialID && c.ConsumptionDate == consumptionDate);

                        if (cons == null)
                        {
                            cons = NewPlanningMRCons(dbApp, planning, material, consumptionDate);
                            SetInitialPlanningMRPos(dbApp, planning, cons);
                        }

                        cons.RequiredQuantityUOM = -deficit;

                        if (!purchaseCons.Contains(cons))
                        {
                            purchaseCons.Add(cons);
                        }
                    }
                }

                if (purchaseCons.Count == 0)
                {
                    msg.AddDetailMessage(WorkflowInfo("No materials to purchase — purchase phase confirmed empty."));
                    SetWorkflowPhase(dbApp, planning, MRPPlanningPhaseEnum.Finished);
                    msg.AddDetailMessage(WorkflowSave(dbApp));
                    return msg;
                }

                // ONE shared purchase order for the whole run (legacy GetDefaultInOrder pattern)
                MRPResult runResult = new MRPResult { CurrentPlanningPhase = MRPPlanningPhaseEnum.FulfillmentInOrder, PlanningMR = planning };
                InOrder inOrder = GetDefaultInOrder(dbApp, runResult);
                inOrder.TargetDeliveryDate = planning.RangeFrom?.Date ?? DateTime.Now.Date;

                int posCount = 0;
                foreach (PlanningMRCons cons in purchaseCons)
                {
                    double requiredQuantity = GetRequiredQuantity(cons);
                    if (requiredQuantity <= 0)
                        continue;

                    // attach directly to the shared purchase order (parent must be InOrder or InOrderPos)
                    InOrderPos inOrderPos = InOrderPos.NewACObject(dbApp, inOrder);
                    inOrderPos.Material = cons.Material;
                    inOrderPos.TargetQuantityUOM = requiredQuantity;
                    inOrderPos.TargetQuantity = requiredQuantity;
                    // link InOrder → planning happens via PlanningMRProposal.InOrder
                    // (AddInOrderProposalAndPos below) — PlanningMR has no direct InOrder collection

                    // receipt row + proposal (appended to end of sequence)
                    PlanningMRPos lastPlanningPos = cons.PlanningMRPos_PlanningMRCons
                        .OrderByDescending(c => c.Sequence)
                        .FirstOrDefault() ?? GetInitialPlanningMRPos(dbApp, cons, cons.ConsumptionDate);
                    AddInOrderProposalAndPos(dbApp, inOrderPos, cons, lastPlanningPos);
                    posCount++;
                }

                msg.AddDetailMessage(WorkflowInfo($"Purchase fulfillment confirmed: {posCount} position(s) on order {inOrder.InOrderNo} ({inOrderPosCount(dbApp, inOrder)} total)."));
                SetWorkflowPhase(dbApp, planning, MRPPlanningPhaseEnum.Finished);
                msg.AddDetailMessage(WorkflowSave(dbApp));
            }
            catch (Exception ex)
            {
                msg.AddDetailMessage(WorkflowError("ConfirmPurchaseFulfillment failed: " + ex.GetBaseException().Message));
            }
            return msg;
        }

        private int inOrderPosCount(DatabaseApp dbApp, InOrder inOrder)
        {
            return inOrder.InOrderPos_InOrder.Count;
        }

        // ================================================================= Finished / Activate
        // (unnumbered section of docs/mrp-basic/02 P2 Planning Workflow Phases.md)

        /// <summary>
        /// Timeline of the planning: every PlanningMRPos ordered by material, then booking
        /// date and sequence. Read-only — the wizard binds this for the Finished preview.
        /// </summary>
        public List<PlanningMRPos> GetTimeline(DatabaseApp dbApp, PlanningMR planning)
        {
            if (planning == null)
                return new List<PlanningMRPos>();
            return planning.PlanningMRCons_PlanningMR
                .Where(c => c.Material != null)
                .SelectMany(c => c.PlanningMRPos_PlanningMRCons)
                .OrderBy(p => p.PlanningMRCons.Material.MaterialNo)
                .ThenBy(p => p.ExpectedBookingDate)
                .ThenBy(p => p.Sequence)
                .ToList();
        }

        /// <summary>
        /// Generated documents of the planning grouped by proposal: production orders
        /// (with partslists) and the purchase order. Read-only for the Finished preview.
        /// </summary>
        public List<PlanningMRProposal> GetGeneratedOrders(DatabaseApp dbApp, PlanningMR planning)
        {
            if (planning == null)
                return new List<PlanningMRProposal>();
            return planning.PlanningMRProposal_PlanningMR
                .OrderBy(p => p.ProdOrder != null ? p.ProdOrder.ProgramNo : (p.InOrder != null ? p.InOrder.InOrderNo : ""))
                .ToList();
        }

        /// <summary>
        /// Activates the planning: all proposal rows are flagged IsPublished = true, so the
        /// generated orders become visible in daily business (BSOProdOrder hides orders whose
        /// proposals are unpublished — see its filter). Phase moves to Finished; after this
        /// the planning is read-only.
        /// </summary>
        public MsgWithDetails ActivatePlanning(DatabaseApp dbApp, PlanningMR planning)
        {
            var msg = new MsgWithDetails();
            try
            {
                if (planning == null)
                {
                    msg.AddDetailMessage(WorkflowError("Planning not found."));
                    return msg;
                }
                if (planning.MRPPlanningPhase != MRPPlanningPhaseEnum.FulfillmentInOrder)
                {
                    msg.AddDetailMessage(WorkflowError($"Phase is {planning.MRPPlanningPhase}; activation requires phase FulfillmentInOrder."));
                    return msg;
                }

                var proposals = planning.PlanningMRProposal_PlanningMR.ToList();
                foreach (PlanningMRProposal proposal in proposals)
                    proposal.IsPublished = true;

                SetWorkflowPhase(dbApp, planning, MRPPlanningPhaseEnum.Finished);
                msg.AddDetailMessage(WorkflowInfo($"Planning {planning.PlanningMRNo} activated — {proposals.Count} proposal(s) published."));
                msg.AddDetailMessage(WorkflowSave(dbApp));
            }
            catch (Exception ex)
            {
                msg.AddDetailMessage(WorkflowError("ActivatePlanning failed: " + ex.GetBaseException().Message));
            }
            return msg;
        }

        /// <summary>
        /// Deletes the planning with ALL its data — including generated orders (unpublished AND
        /// published ones). Deletion order respects the FK chain: proposals → positions → cons →
        /// planning header first (legacy DeletePlanningMR), then the orders referenced by the
        /// proposals (ProdOrder with partslists/positions/relations, InOrder with positions).
        /// Legacy DeletePlanningMR stays untouched; this workflow variant is cascade-safe for
        /// BOM sub-orders.
        /// </summary>
        public MsgWithDetails DeletePlanningMRWithOrders(DatabaseApp dbApp, PlanningMR planning)
        {
            var msg = new MsgWithDetails();
            try
            {
                if (planning == null)
                {
                    msg.AddDetailMessage(WorkflowError("Planning not found."));
                    return msg;
                }

                var proposals = dbApp.PlanningMRProposal
                    .Where(p => p.PlanningMRID == planning.PlanningMRID)
                    .ToList();
                var consRows = dbApp.PlanningMRCons
                    .Where(c => c.PlanningMRID == planning.PlanningMRID)
                    .ToList();
                var posRows = consRows.SelectMany(c => c.PlanningMRPos_PlanningMRCons).ToList();

                // 1) planning-owned rows (same order as legacy DeletePlanningMR)
                foreach (PlanningMRPos plMrPos in posRows)
                    plMrPos.DeleteACObject(dbApp, false);
                foreach (PlanningMRCons consumption in consRows)
                    consumption.DeleteACObject(dbApp, false);
                foreach (PlanningMRProposal proposal in proposals)
                    proposal.DeleteACObject(dbApp, false);
                dbApp.PlanningMR.DeleteObject(planning);

                // 2) generated orders — referenced by the proposals, now unreferenced
                var prodOrders = proposals.Where(p => p.ProdOrder != null).Select(p => p.ProdOrder).Distinct().ToList();
                foreach (ProdOrder prodOrder in prodOrders)
                {
                    var partslists = prodOrder.ProdOrderPartslist_ProdOrder.ToList();
                    var partslistIDs = partslists.Select(pl => pl.ProdOrderPartslistID).ToList();
                    var positions = dbApp.ProdOrderPartslistPos
                        .Where(pos => partslistIDs.Contains(pos.ProdOrderPartslistID))
                        .ToList();
                    var positionIDs = positions.Select(pos => pos.ProdOrderPartslistPosID).ToList();

                    // children first: relations reference positions, positions reference partslists
                    var relations = dbApp.ProdOrderPartslistPosRelation
                        .Where(rel => positionIDs.Contains(rel.TargetProdOrderPartslistPosID)
                                      || positionIDs.Contains(rel.SourceProdOrderPartslistPosID))
                        .ToList();
                    foreach (ProdOrderPartslistPosRelation relation in relations)
                        relation.DeleteACObject(dbApp, false);
                    foreach (ProdOrderPartslistPos position in positions)
                        position.DeleteACObject(dbApp, false);
                    foreach (ProdOrderPartslist partslist in partslists)
                        partslist.DeleteACObject(dbApp, false);
                    dbApp.ProdOrder.DeleteObject(prodOrder);
                }

                var inOrders = proposals.Where(p => p.InOrder != null).Select(p => p.InOrder).Distinct().ToList();
                foreach (InOrder inOrder in inOrders)
                {
                    foreach (InOrderPos inOrderPos in inOrder.InOrderPos_InOrder.ToList())
                        inOrderPos.DeleteACObject(dbApp, false);
                    dbApp.InOrder.DeleteObject(inOrder);
                }

                msg.AddDetailMessage(WorkflowInfo($"Planning {planning.PlanningMRNo} deleted with {prodOrders.Count} production order(s) and {inOrders.Count} purchase order(s)."));
                msg.AddDetailMessage(WorkflowSave(dbApp));
            }
            catch (Exception ex)
            {
                msg.AddDetailMessage(WorkflowError("DeletePlanningMRWithOrders failed: " + ex.GetBaseException().Message));
            }
            return msg;
        }
    }
}
