using gip.core.datamodel;
using gip.mes.datamodel;
using System;
using System.Collections.Generic;
using System.Linq;

namespace gip.mes.facility
{
    /// <summary>
    /// Test-data PART of MRPPlanningManager: methods that only prepare/simulate data
    /// for testing (curated RB/CB materials, [MRP-SIM] OutOrder copies).
    /// They are NOT part of MRP plan generation and assume the underlying data exists.
    /// Ported from mrp-playground (tasks/[done] 01-data-layer.md, P1 milestone) —
    /// menu items: MaterialsTest / OutOrders / ProdOrders &amp; cleanup.
    /// </summary>
    public partial class MRPPlanningManager
    {
        public const string SimMarker = "[MRP-SIM]";
        private const string SimUser = "MRP-SIM";
        private const short ProcedureNone = 0;
        private const short ProcedureRequirementBased = 1;
        private const short ProcedureConsumptionBased = 2;
        private const short MaterialPosTypeOutwardRoot = 2110;

        // ------------------------------------------------------------------ P1.0

        /// <summary>Sets Material.MRPProcedureIndex = 0 for ALL materials.</summary>
        public MsgWithDetails ResetAllMaterialsToNone()
        {
            var msg = new MsgWithDetails();
            DatabaseApp db = new DatabaseApp();
            List<Material> materials = db.Material
                .Where(m => m.MRPProcedureIndex != ProcedureNone)
                .ToList();
            foreach (Material material in materials)
            {
                material.MRPProcedureIndex = ProcedureNone;
                material.UpdateName = SimUser;
                material.UpdateDate = DateTime.Now;
            }
            msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Info, Message = $"Reset {materials.Count} materials to MRPProcedureIndex=0 (None)." });
            msg.AddDetailMessage(WorkflowSave(db));
            return msg;
        }

        // ------------------------------------------------------------------ P1.1

        /// <summary>Sets one material's MRP procedure (0 = remove from planning).</summary>
        public MsgWithDetails SetMaterialProcedure(DatabaseApp dbApp, Material material, short procedure)
        {
            var msg = new MsgWithDetails();
            if (procedure != ProcedureNone && procedure != ProcedureRequirementBased && procedure != ProcedureConsumptionBased)
            {
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = $"Invalid MRPProcedureIndex {procedure} (allowed: 0, 1, 2)." });
                return msg;
            }
            if (material == null)
            {
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = "Material not found." });
                return msg;
            }

            material.MRPProcedureIndex = procedure;
            material.UpdateName = SimUser;
            material.UpdateDate = DateTime.Now;
            msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Info, Message = $"Material {material.MaterialNo} '{material.MaterialName1}' set to procedure {procedure}." });
            msg.AddDetailMessage(WorkflowSave(dbApp));
            return msg;
        }

        /// <summary>
        /// Sets MRPProcedureIndex for a list of materials in ONE save — the bulk write path
        /// for the grid selection (IsSelected checkboxes), mirroring the per-material
        /// <see cref="SetMaterialProcedure"/> validation.
        /// </summary>
        public MsgWithDetails SetMaterialProcedureBulk(DatabaseApp dbApp, List<Material> materials, short procedure)
        {
            var msg = new MsgWithDetails();
            if (procedure != ProcedureNone && procedure != ProcedureRequirementBased && procedure != ProcedureConsumptionBased)
            {
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = $"Invalid MRPProcedureIndex {procedure} (allowed: 0, 1, 2)." });
                return msg;
            }
            if (materials == null || materials.Count == 0)
            {
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Warning, Message = "No materials selected." });
                return msg;
            }

            int changed = 0;
            foreach (Material material in materials)
            {
                if (material.MRPProcedureIndex == procedure)
                    continue;
                material.MRPProcedureIndex = procedure;
                material.UpdateName = SimUser;
                material.UpdateDate = DateTime.Now;
                changed++;
            }
            msg.AddDetailMessage(WorkflowSave(dbApp));
            if (msg.IsSucceded())
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Info, Message = $"Procedure {procedure} set on {changed} of {materials.Count} selected materials." });
            return msg;
        }

        /// <summary>
        /// Sets MRPProcedureIndex for every material that has an open OutOrderPos with TargetDeliveryDate
        /// (or a null position date with an order header date) inside [from, to). Used to convert all
        /// materials that actually sell in a period to requirement-based planning.
        /// </summary>
        public MsgWithDetails SetMaterialProcedureByDeliveryRange(DatabaseApp dbApp, DateTime from, DateTime to, short procedure)
        {
            var msg = new MsgWithDetails();
            if (procedure != ProcedureNone && procedure != ProcedureRequirementBased && procedure != ProcedureConsumptionBased)
            {
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = $"Invalid MRPProcedureIndex {procedure} (allowed: 0, 1, 2)." });
                return msg;
            }
            if (to <= from)
            {
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = "'To' must be after 'From'." });
                return msg;
            }

            DateTime toExclusive = to.Date.AddDays(1);
            short[] openStateIndexes = { (short)MDOutOrderState.OutOrderStates.Created, (short)MDOutOrderState.OutOrderStates.InProcess };

            var materialIDs = dbApp.OutOrderPos
                .Where(pos => pos.MaterialID != null
                    && pos.MaterialPosTypeIndex == MaterialPosTypeOutwardRoot
                    && pos.OutOrder != null
                    && pos.OutOrder.MDOutOrderState != null
                    && openStateIndexes.Contains(pos.OutOrder.MDOutOrderState.MDOutOrderStateIndex)
                    && ((pos.TargetDeliveryDate != null && pos.TargetDeliveryDate >= from && pos.TargetDeliveryDate < toExclusive)
                        || (pos.TargetDeliveryDate == null && pos.OutOrder.TargetDeliveryDate >= from && pos.OutOrder.TargetDeliveryDate < toExclusive)))
                .Select(pos => pos.MaterialID)
                .Distinct()
                .ToList();

            if (materialIDs.Count == 0)
            {
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Warning, Message = "No open OutOrder positions with delivery dates in the range — nothing to change." });
                return msg;
            }

            List<Material> materials = dbApp.Material
                .Where(m => materialIDs.Contains(m.MaterialID))
                .ToList();
            int changed = 0;
            foreach (Material material in materials)
            {
                if (material.MRPProcedureIndex == procedure)
                    continue;
                material.MRPProcedureIndex = procedure;
                material.UpdateName = SimUser;
                material.UpdateDate = DateTime.Now;
                changed++;
            }
            msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Info, Message = $"Delivery range {from:dd.MM.yyyy}–{to:dd.MM.yyyy}: {materialIDs.Count} materials found, {changed} set to procedure {procedure}." });
            msg.AddDetailMessage(WorkflowSave(dbApp));
            return msg;
        }

        /// <summary>Lists currently flagged materials (optionally filtered by procedure) with evidence counts.</summary>
        public List<ProcedureMaterialModel> GetProcedureMaterials(DatabaseApp dbApp, short? procedure = null)
        {
            List<Material> materials = dbApp.Material
                .Where(m => m.MRPProcedureIndex != ProcedureNone)
                .ToList();

            if (procedure.HasValue)
                materials = materials.Where(m => m.MRPProcedureIndex == procedure.Value).ToList();

            return ToProcedureMaterialModels(dbApp, materials);
        }

        /// <summary>
        /// Lists materials for the MRP procedure grid: free-text search over MaterialNo /
        /// MaterialName1 (SQL LIKE, case-insensitive through the DB collation) and an optional
        /// IsIntermediate filter (null = no filter). Unlike <see cref="GetProcedureMaterials"/>
        /// this returns ALL matching materials — including unflagged ones (procedure None) —
        /// so the grid can flag or unflag them directly.
        /// </summary>
        public List<ProcedureMaterialModel> GetMaterialsForProcedure(DatabaseApp dbApp, string searchText, bool? isIntermediate, bool materialInOutorders, short? procedure = null)
        {
            string search = (searchText ?? "").Trim();

            IQueryable<Material> query = dbApp.Material;
            if (procedure.HasValue)
                query = query.Where(m => m.MRPProcedureIndex == procedure.Value);
            if (isIntermediate.HasValue)
                query = query.Where(m => m.IsIntermediate == isIntermediate.Value);
            if (search != "")
                query = query.Where(m => m.MaterialNo.Contains(search) || m.MaterialName1.Contains(search));

            if(materialInOutorders)
            {
                query = query.Where(c=>c.OutOrderPos_Material.Any());
            }

            List<Material> materials = query.OrderBy(m => m.MaterialNo).ToList();
            return ToProcedureMaterialModels(dbApp, materials);
        }

        /// <summary>Builds ProcedureMaterialModel rows (incl. evidence counts) for the given materials.</summary>
        private List<ProcedureMaterialModel> ToProcedureMaterialModels(DatabaseApp dbApp, List<Material> materials)
        {
            DateTime from = DateTime.Now.AddDays(-365);

            var orderCounts = dbApp.OutOrderPos
                .Where(p => p.TargetDeliveryDate >= from)
                .GroupBy(p => p.MaterialID)
                .Select(g => new { MaterialID = g.Key, Count = g.Count() })
                .ToDictionary(x => x.MaterialID, x => x.Count);

            var bookingCounts = dbApp.FacilityBooking
                .Where(b => b.OutwardMaterialID != null && b.StorageDate >= from)
                .GroupBy(b => b.OutwardMaterialID.Value)
                .Select(g => new { MaterialID = g.Key, Count = g.Count() })
                .ToDictionary(x => x.MaterialID, x => x.Count);

            var stocks = dbApp.MaterialStock
                .GroupBy(s => s.MaterialID)
                .Select(g => new { MaterialID = g.Key, Stock = g.Sum(s => s.StockQuantity) })
                .ToDictionary(x => x.MaterialID, x => x.Stock);

            return materials
                .Select(m =>
                {
                    int orderCount;
                    orderCounts.TryGetValue(m.MaterialID, out orderCount);
                    int bookingCount;
                    bookingCounts.TryGetValue(m.MaterialID, out bookingCount);
                    double stock;
                    stocks.TryGetValue(m.MaterialID, out stock);
                    return new ProcedureMaterialModel
                    {
                        MaterialID = m.MaterialID,
                        MaterialNo = m.MaterialNo,
                        MaterialName1 = m.MaterialName1,
                        ProcedureIndex = m.MRPProcedureIndex,
                        IsIntermediate = m.IsIntermediate,
                        Unit = m.BaseMDUnit != null ? m.BaseMDUnit.ISOCode : "",
                        RecentOrderCount = orderCount,
                        RecentBookingCount = bookingCount,
                        StockQuantity = stock
                    };
                })
                .OrderBy(m => m.ProcedureIndex).ThenBy(m => m.MaterialNo)
                .ToList();
        }

        // ------------------------------------------------------------------ P1.2

        /// <summary>
        /// Generates a week's set of [MRP-SIM] OutOrders: random existing customers,
        /// RB materials (MRPProcedureIndex=1) with quantities derived from their
        /// historical OutOrderPos, delivery dates spread over weekStart..+6.
        /// When <paramref name="selectedMaterials"/> is provided, ONLY those materials are used
        /// (any procedure — user explicitly chose them); otherwise the flagged pool applies.
        /// </summary>
        public MsgWithDetails GenerateTestOutOrders(DatabaseApp dbApp, DateTime weekStart, int ordersCount = 10, int maxPosPerOrder = 5,
            bool flagMaterialsAsRB = false, List<Material> selectedMaterials = null)
        {
            var msg = new MsgWithDetails();
            weekStart = weekStart.Date;

            if (weekStart < DateTime.Today.AddDays(-14))
            {
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = "weekStart is more than 2 weeks in the past — refusing to seed historical weeks." });
                return msg;
            }
            if (ordersCount < 1 || ordersCount > 100)
            {
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = "ordersCount must be between 1 and 100." });
                return msg;
            }
            if (maxPosPerOrder < 1 || maxPosPerOrder > 20)
            {
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = "maxPosPerOrder must be between 1 and 20." });
                return msg;
            }

            // material pool: user-selected materials take priority; otherwise the flagged pool
            // (RB materials, plus unflagged ones with sales history when flagging is enabled)
            bool includeUnflagged = flagMaterialsAsRB;
            bool useSelection = selectedMaterials != null && selectedMaterials.Count > 0;
            short requierementBased = ProcedureRequirementBased;
            short procedureNone = ProcedureNone;
            Guid[] selectedMaterialIDs = selectedMaterials.Select(s => s.MaterialID).ToArray();
            var materialStatsQuery = dbApp.OutOrderPos
                .Where(p => p.Material != null && p.TargetQuantityUOM > 0
                            && (useSelection
                                ? selectedMaterialIDs.Contains(p.MaterialID)
                                : (p.Material.MRPProcedureIndex == requierementBased
                                    || (includeUnflagged && p.Material.MRPProcedureIndex == procedureNone))));
            var materialStats = materialStatsQuery
                .GroupBy(p => new { p.MaterialID, p.Material.MaterialNo, p.Material.MaterialName1 })
                .Select(g => new
                {
                    g.Key.MaterialID,
                    g.Key.MaterialNo,
                    g.Key.MaterialName1,
                    AvgQuantity = g.Average(p => p.TargetQuantityUOM)
                })
                .ToList();
            if (materialStats.Count == 0)
            {
                msg.AddDetailMessage(new Msg()
                {
                    MessageLevel = eMsgLevel.Error,
                    Message = useSelection
                        ? "None of the selected materials has historical OutOrderPos quantities — pick materials with sales history."
                        : "No RB materials (MRPProcedureIndex=1) with historical OutOrderPos found — curate the material set first."
                });
                return msg;
            }

            if (flagMaterialsAsRB)
            {
                // convert every material used in the generated orders to RequirementBased
                var usedIDs = materialStats.Select(s => s.MaterialID).ToList();
                short procedureRequirementBased = ProcedureRequirementBased;
                List<Material> toFlag = dbApp.Material
                    .Where(m => usedIDs.Contains(m.MaterialID) && m.MRPProcedureIndex != procedureRequirementBased)
                    .ToList();
                foreach (Material material in toFlag)
                {
                    material.MRPProcedureIndex = ProcedureRequirementBased;
                    material.UpdateName = SimUser;
                    material.UpdateDate = DateTime.Now;
                }
                if (toFlag.Count > 0)
                    msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Info, Message = $"{toFlag.Count} materials flagged as RequirementBased (used in generated orders)." });
            }

            // customers: prefer IsCustomer+IsActive; fallback cascade for playground DBs
            // (DostofarmV4 has real companies but all flags false) — then any Company used by a real OutOrder,
            // then any Company at all. Random CompanyPerson-less partners are fine for simulation orders.
            List<Guid> customerIDs = dbApp.Company
                .Where(c => c.IsCustomer && c.IsActive)
                .Select(c => c.CompanyID)
                .ToList();
            if (customerIDs.Count == 0)
            {
                customerIDs = dbApp.OutOrder
                    .Select(o => o.CustomerCompanyID)
                    .Distinct()
                    .ToList();
                if (customerIDs.Count > 0)
                    msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Info, Message = $"No IsCustomer+IsActive companies — falling back to {customerIDs.Count} companies already used on real OutOrders." });
            }
            if (customerIDs.Count == 0)
            {
                customerIDs = dbApp.Company
                    .Select(c => c.CompanyID)
                    .ToList();
                if (customerIDs.Count > 0)
                    msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Info, Message = $"No customer-flagged companies — falling back to all {customerIDs.Count} Company records." });
            }
            if (customerIDs.Count == 0)
            {
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = "No customer companies found (Company table is empty)." });
                return msg;
            }

            // Template order/pos: real records provide all mandatory MD* FK values.
            OutOrder templateOrder = dbApp.OutOrder
                .OrderByDescending(o => o.OutOrderDate)
                .FirstOrDefault();
            OutOrderPos templatePos = dbApp.OutOrderPos
                .OrderByDescending(p => p.InsertDate)
                .FirstOrDefault();
            if (templateOrder == null || templatePos == null)
            {
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = "No existing OutOrder/OutOrderPos records to use as template (mandatory FK fields)." });
                return msg;
            }

            Guid createdStateID = dbApp.MDOutOrderPosState
                .Where(s => s.MDKey == "Created")
                .Select(s => s.MDOutOrderPosStateID)
                .FirstOrDefault();
            if (createdStateID == Guid.Empty)
            {
                createdStateID = dbApp.MDOutOrderPosState
                    .Where(s => s.IsDefault)
                    .Select(s => s.MDOutOrderPosStateID)
                    .FirstOrDefault();
            }
            if (createdStateID == Guid.Empty)
            {
                msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = "MDOutOrderPosState 'Created' not found." });
                return msg;
            }

            var random = new Random();
            string stamp = DateTime.Now.ToString("yyyyMMddHHmmssfff");
            int posTotal = 0;

            for (int i = 1; i <= ordersCount; i++)
            {
                Guid customerID = customerIDs[random.Next(customerIDs.Count)];
                int posCount = random.Next(1, maxPosPerOrder + 1);
                DateTime orderTargetDelivery = weekStart.AddDays(random.Next(7));

                var simOrder = new OutOrder();
                simOrder.OutOrderID = Guid.NewGuid();
                simOrder.OutOrderNo = $"MRPSIM-{stamp}-{i:D3}";
                simOrder.OutOrderDate = DateTime.Now;
                simOrder.BasedOnOutOfferID = templateOrder.BasedOnOutOfferID;
                simOrder.MDOutOrderTypeID = templateOrder.MDOutOrderTypeID;
                simOrder.MDOutOrderStateID = templateOrder.MDOutOrderStateID;
                simOrder.MDTermOfPaymentID = templateOrder.MDTermOfPaymentID;
                simOrder.CPartnerCompanyID = customerID;
                simOrder.CustomerCompanyID = customerID;
                simOrder.CustOrderNo = $"SIM{stamp.Substring(2, 12)}-{i:D3}";
                simOrder.TargetDeliveryDate = orderTargetDelivery;
                simOrder.TargetDeliveryMaxDate = weekStart.AddDays(6);
                simOrder.MDTimeRangeID = templateOrder.MDTimeRangeID;
                simOrder.MDDelivTypeID = templateOrder.MDDelivTypeID;
                simOrder.MDCurrencyID = templateOrder.MDCurrencyID;
                simOrder.Comment = $"{SimMarker} test demand for week {weekStart:yyyy-MM-dd}";
                // root entity: ObjectContext pattern
                dbApp.OutOrder.AddObject(simOrder);

                for (int p = 1; p <= posCount; p++)
                {
                    var stat = materialStats[random.Next(materialStats.Count)];
                    double quantity = Math.Round(Math.Max(1, stat.AvgQuantity * (0.7 + random.NextDouble() * 0.6)), 2);
                    DateTime deliveryDay = weekStart.AddDays(random.Next(7));

                    var pos = new OutOrderPos();
                    pos.OutOrderPosID = Guid.NewGuid();
                    pos.OutOrderPosID = pos.OutOrderPosID; // keep explicit
                    pos.OutOrderID = simOrder.OutOrderID;
                    pos.ParentOutOrderPosID = templatePos.ParentOutOrderPosID;
                    pos.MDTimeRangeID = templatePos.MDTimeRangeID;
                    pos.MDOutOrderPosStateID = createdStateID;
                    pos.MDDelivPosStateID = templatePos.MDDelivPosStateID;
                    pos.MDDelivPosLoadStateID = templatePos.MDDelivPosLoadStateID;
                    pos.MDTransportModeID = templatePos.MDTransportModeID;
                    pos.MDToleranceStateID = templatePos.MDToleranceStateID;
                    pos.MDOutOrderPlanStateID = templatePos.MDOutOrderPlanStateID;
                    pos.MDTourplanPosStateID = templatePos.MDTourplanPosStateID;
                    pos.CompanyAddressUnloadingpointID = templatePos.CompanyAddressUnloadingpointID;
                    pos.LineNumber = p.ToString();
                    // always a root sales position — the MRP chain (material filter, requirements)
                    // only counts MaterialPosTypeIndex 2110 (OutwardRoot); a template position of
                    // another type (e.g. 2210 OutwardAddition) must not leak into the simulation
                    pos.MaterialPosTypeIndex = MaterialPosTypeOutwardRoot;
                    pos.MDCountrySalesTaxID = templatePos.MDCountrySalesTaxID;
                    pos.MDCountrySalesTaxMDMaterialGroupID = templatePos.MDCountrySalesTaxMDMaterialGroupID;
                    pos.MDCountrySalesTaxMaterialID = templatePos.MDCountrySalesTaxMaterialID;
                    pos.Sequence = p;
                    pos.MaterialID = stat.MaterialID;
                    pos.MDUnitID = templatePos.MDUnitID;
                    pos.TargetQuantityUOM = quantity;
                    pos.TargetQuantity = quantity;
                    pos.ActualQuantityUOM = 0;
                    pos.ActualQuantity = 0;
                    pos.TargetDeliveryDate = orderTargetDelivery;
                    pos.TargetDeliveryMaxDate = orderTargetDelivery;
                    pos.Comment = SimMarker;
                    simOrder.OutOrderPos_OutOrder.Add(pos);
                    posTotal++;
                }
            }

            msg.AddDetailMessage(WorkflowSave(dbApp));
            if (!msg.IsSucceded())
                return msg;
            msg.AddDetailMessage(new Msg() { MessageLevel = eMsgLevel.Info, Message = $"Generated {ordersCount} [MRP-SIM] OutOrders with {posTotal} positions for week {weekStart:yyyy-MM-dd}." });
            return msg;
        }

        /// <summary>Lists generated [MRP-SIM] orders (optionally filtered by delivery week).</summary>
        public List<SimOutOrderModel> GetSimOutOrders(DatabaseApp dbApp, DateTime? weekStart = null)
        {
            return weekStart.HasValue
                ? GetSimOutOrdersInPeriod(dbApp, weekStart.Value, weekStart.Value.AddDays(7))
                : GetSimOutOrdersInPeriod(dbApp, null, null);
        }

        /// <summary>
        /// Lists generated [MRP-SIM] orders having positions with a delivery date inside
        /// [from, to] (to is INCLUSIVE — internally widened to the next midnight).
        /// Nulls on both = no period filter.
        /// </summary>
        public List<SimOutOrderModel> GetSimOutOrdersInPeriod(DatabaseApp dbApp, DateTime? from, DateTime? to)
        {
            var query = dbApp.OutOrder
                .Where(o => o.Comment != null && o.Comment.StartsWith(SimMarker));
            if (from.HasValue && to.HasValue)
            {
                DateTime fromDate = from.Value.Date;
                DateTime toExclusive = to.Value.Date.AddDays(1);
                query = query.Where(o => o.OutOrderPos_OutOrder.Any(p => p.TargetDeliveryDate >= fromDate && p.TargetDeliveryDate < toExclusive));
            }

            var orders = query
                .OrderByDescending(o => o.OutOrderDate)
                .ToList();
            if (orders.Count == 0)
                return new List<SimOutOrderModel>();

            var orderIDs = orders.Select(o => o.OutOrderID).ToList();
            var positions = dbApp.OutOrderPos
                .Where(p => orderIDs.Contains(p.OutOrderID))
                .ToList()
                .GroupBy(p => p.OutOrderID)
                .ToDictionary(g => g.Key, g => g.ToList());

            return orders.Select(o =>
            {
                var model = new SimOutOrderModel
                {
                    OutOrderID = o.OutOrderID,
                    OutOrderNo = o.OutOrderNo,
                    CustomerName = o.CustomerCompany != null ? o.CustomerCompany.CompanyName : "",
                    TargetDeliveryDate = o.TargetDeliveryDate,
                    PosCount = o.OutOrderPos_OutOrder.Count
                };
                if (positions.TryGetValue(o.OutOrderID, out var list))
                {
                    model.Positions = list.Select(p => new SimOutOrderPosModel
                    {
                        MaterialNo = p.Material != null ? p.Material.MaterialNo : "",
                        MaterialName1 = p.Material != null ? p.Material.MaterialName1 : "",
                        TargetQuantityUOM = p.TargetQuantityUOM,
                        Unit = p.Material != null && p.Material.BaseMDUnit != null ? p.Material.BaseMDUnit.ISOCode : "",
                        TargetDeliveryDate = p.TargetDeliveryDate
                    }).ToList();
                }
                return model;
            }).ToList();
        }

        /// <summary>Deletes generated [MRP-SIM] orders (all, or only one delivery week).</summary>
        public MsgWithDetails DeleteSimOutOrders(DatabaseApp dbApp, DateTime? weekStart = null)
        {
            return weekStart.HasValue
                ? DeleteSimOutOrdersInPeriod(dbApp, weekStart.Value, weekStart.Value.AddDays(7))
                : DeleteSimOutOrdersInPeriod(dbApp, null, null);
        }

        /// <summary>
        /// Deletes generated [MRP-SIM] orders having positions with a delivery date inside
        /// [from, to] (to is INCLUSIVE — internally widened to the next midnight).
        /// Nulls on both = delete ALL [MRP-SIM] orders.
        /// </summary>
        public MsgWithDetails DeleteSimOutOrdersInPeriod(DatabaseApp dbApp, DateTime? from, DateTime? to)
        {
            var msg = new MsgWithDetails();
            var simOrders = dbApp.OutOrder
                .Where(o => o.Comment != null && o.Comment.StartsWith(SimMarker))
                .ToList();

            if (from.HasValue && to.HasValue)
            {
                DateTime fromDate = from.Value.Date;
                DateTime toExclusive = to.Value.Date.AddDays(1);
                simOrders = simOrders
                    .Where(o => o.OutOrderPos_OutOrder.Any(p => p.TargetDeliveryDate >= fromDate && p.TargetDeliveryDate < toExclusive))
                    .ToList();
            }

            foreach (OutOrder order in simOrders)
            {
                foreach (OutOrderPos pos in order.OutOrderPos_OutOrder.ToList())
                    pos.DeleteACObject(dbApp, false);
                order.DeleteACObject(dbApp, false);
            }

            int orderCount = simOrders.Count;
            msg.AddDetailMessage(WorkflowSave(dbApp));
            if (msg.IsSucceded())
                msg.AddDetailMessage(new Msg()
                {
                    MessageLevel = eMsgLevel.Info,
                    Message = $"Deleted {orderCount} [MRP-SIM] OutOrders"
                              + (from.HasValue && to.HasValue
                                  ? $" for period {from.Value:dd.MM.yyyy}-{to.Value:dd.MM.yyyy}."
                                  : ".")
                });
            return msg;
        }

        // ------------------------------------------------------------------ P1.3

        /// <summary>
        /// Sets TargetDeliveryDate inside the planning week for open prod orders
        /// (Neu angelegt / In Produktion) that have NULL dates on their partslists.
        /// </summary>
        public MsgWithDetails EnsureOpenProdOrderDates(DatabaseApp dbApp, DateTime weekStart)
        {
            var msg = new MsgWithDetails();
            weekStart = weekStart.Date;
            string[] openStateKeys = { "Neu angelegt", "In Produktion" };

            var openPartslists = dbApp.ProdOrderPartslist
                .Where(pl => pl.TargetDeliveryDate == null
                             && pl.MDProdOrderState != null
                             && openStateKeys.Contains(pl.MDProdOrderState.MDKey))
                .ToList();

            foreach (ProdOrderPartslist partslist in openPartslists)
            {
                partslist.TargetDeliveryDate = weekStart.AddDays(3);
                partslist.UpdateName = SimUser;
                partslist.UpdateDate = DateTime.Now;
            }

            int changed = openPartslists.Count;
            msg.AddDetailMessage(WorkflowSave(dbApp));
            if (msg.IsSucceded())
                msg.AddDetailMessage(new Msg()
                {
                    MessageLevel = eMsgLevel.Info,
                    Message = $"Set TargetDeliveryDate={weekStart.AddDays(3):yyyy-MM-dd} on {changed} open ProdOrderPartslist records."
                });
            return msg;
        }

        // ------------------------------------------------------------------ P1.4

        /// <summary>
        /// Full simulation rollback: deletes [MRP-SIM] orders and all planning records.
        /// The curated RB/CB material set is NOT touched.
        /// </summary>
        public MsgWithDetails CleanupSimulation(DatabaseApp dbApp)
        {
            var msg = new MsgWithDetails();

            // 1. Planning records (children first — all reference PlanningMR only).
            List<PlanningMRPos> planningMRPos = dbApp.PlanningMRPos.ToList();
            List<PlanningMRProposal> proposals = dbApp.PlanningMRProposal.ToList();
            List<PlanningMRCons> planningMRCons = dbApp.PlanningMRCons.ToList();
            List<PlanningMR> plannings = dbApp.PlanningMR.ToList();

            foreach (PlanningMRPos plMrPos in planningMRPos)
                plMrPos.DeleteACObject(dbApp, false);
            foreach (PlanningMRProposal proposal in proposals)
                proposal.DeleteACObject(dbApp, false);
            foreach (PlanningMRCons consumption in planningMRCons)
                consumption.DeleteACObject(dbApp, false);
            foreach (PlanningMR planning in plannings)
                dbApp.PlanningMR.DeleteObject(planning);

            // 2. [MRP-SIM] orders.
            var simOrders = dbApp.OutOrder
                .Where(o => o.Comment != null && o.Comment.StartsWith(SimMarker))
                .ToList();
            foreach (OutOrder order in simOrders)
            {
                foreach (OutOrderPos pos in order.OutOrderPos_OutOrder.ToList())
                    pos.DeleteACObject(dbApp, false);
                order.DeleteACObject(dbApp, false);
            }

            msg.AddDetailMessage(WorkflowSave(dbApp));
            if (msg.IsSucceded())
                msg.AddDetailMessage(new Msg()
                {
                    MessageLevel = eMsgLevel.Info,
                    Message = $"Cleanup done: PlanningMR={plannings.Count}, Cons={planningMRCons.Count}, Pos={planningMRPos.Count}, Proposal={proposals.Count}, " +
                              $"[MRP-SIM] OutOrders={simOrders.Count} deleted. Curated material set untouched."
                });
            return msg;
        }
    }
}
