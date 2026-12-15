using gip.core.autocomponent;
using gip.core.datamodel;
using gip.mes.datamodel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace gip.mes.facility
{
    [ACClassInfo(Const.PackName_VarioManufacturing, ConstApp.PlanningMR, Global.ACKinds.TPARole, Global.ACStorableTypes.NotStorable, false, false)]

    public partial class MRPPlanningManager : PARole
    {
        #region const
        public const string C_DefaultServiceACIdentifier = "MRPPlanningManager";
        #endregion

        #region c´tors

        public MRPPlanningManager(gip.core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
            : base(acType, content, parentACObject, parameter, acIdentifier)
        {
        }

        public override bool ACInit(Global.ACStartTypes startChildMode = Global.ACStartTypes.Automatic)
        {
            if (!base.ACInit(startChildMode))
                return false;
            return true;
        }

        public override Task<bool> ACDeInit(bool deleteACClassTask = false)
        {


            return base.ACDeInit(deleteACClassTask);
        }

        #endregion

        #region static Methods
        public static MRPPlanningManager GetServiceInstance(ACComponent requester)
        {
            return GetServiceInstance<MRPPlanningManager>(requester, C_DefaultServiceACIdentifier, CreationBehaviour.OnlyLocal);
        }

        public static ACRef<MRPPlanningManager> ACRefToServiceInstance(ACComponent requester)
        {
            MRPPlanningManager serviceInstance = GetServiceInstance(requester) as MRPPlanningManager;
            if (serviceInstance != null)
                return new ACRef<MRPPlanningManager>(serviceInstance, requester);
            return null;
        }

        #endregion

        #region Wizard

        public MRPResult DoPlanningForward(DatabaseApp databaseApp, ACProdOrderManager prodOrderManager, MRPResult mRPResult)
        {
            try
            {
                if (mRPResult.PlanningMR.MRPPlanningPhase == MRPPlanningPhaseEnum.Finished)
                {
                    return mRPResult;
                }


                switch (mRPResult.CurrentPlanningPhase)
                {
                    case MRPPlanningPhaseEnum.PlanDefinition:
                        break;
                    case MRPPlanningPhaseEnum.MaterialSelection:
                        if (!mRPResult.PlanningMR.PlanningMRCons_PlanningMR.Any())
                        {
                            CreatePlanningMRCons(databaseApp, mRPResult.PlanningMR);
                        }
                        break;
                    case MRPPlanningPhaseEnum.ConsumptionBased:
                        mRPResult.PlanningPosition = GetCreatePlanningMRConsumptionModel(databaseApp, mRPResult.PlanningMR, MRPProcedure.ConsumptionBased);
                        mRPResult.PlanningPosition = CalculateByConsumption(databaseApp, mRPResult, mRPResult.PlanningPosition);
                        List<ConsumptionModel> consByReq = CalculateMaterialsByRequirements(databaseApp, mRPResult, mRPResult.PlanningPosition);
                        if (consByReq.Any())
                        {
                            CalculateByRequirements(databaseApp, consByReq);
                        }
                        break;
                    case MRPPlanningPhaseEnum.RequirementBased:
                        mRPResult.PlanningPosition = GetCreatePlanningMRConsumptionModel(databaseApp, mRPResult.PlanningMR, MRPProcedure.RequirementBased);
                        mRPResult.PlanningPosition = CalculateMaterialsByRequirements(databaseApp, mRPResult, mRPResult.PlanningPosition);
                        if (mRPResult.PlanningPosition.Any())
                        {
                            CalculateByRequirements(databaseApp, mRPResult.PlanningPosition);
                        }
                        break;
                    case MRPPlanningPhaseEnum.FulfillmentProduction:
                        DoFulfillmentProduction(databaseApp, prodOrderManager, mRPResult);
                        break;
                    case MRPPlanningPhaseEnum.FulfillmentInOrder:
                        DoFulfillmentInOrder(databaseApp, prodOrderManager, mRPResult);
                        break;
                    case MRPPlanningPhaseEnum.Finished:
                        break;
                    default:
                        break;
                }

                MsgWithDetails saveMsg = databaseApp.ACSaveChanges();
                if (saveMsg != null && !saveMsg.IsSucceded())
                {
                    databaseApp.ACUndoChanges();
                    mRPResult.Msg.AddDetailMessage(saveMsg);
                }
                else
                {
                    mRPResult.PlanningMR.MRPPlanningPhase = mRPResult.CurrentPlanningPhase;
                    databaseApp.ACSaveChanges();
                }
            }
            catch (Exception ex)
            {
                mRPResult.Msg.AddDetailMessage(new Msg { MessageLevel = eMsgLevel.Exception, Message = ex.Message });
            }

            return mRPResult;
        }

        public void DeleteConsumption(DatabaseApp databaseApp, ConsumptionModel consumption)
        {
            if (!consumption.PlanningMRCons.PlanningMRPos_PlanningMRCons.Any() || consumption.PlanningMRCons.PlanningMRPos_PlanningMRCons.Count() == 1)
            {
                foreach (var posItem in consumption.PlanningMRCons.PlanningMRPos_PlanningMRCons.ToArray())
                {
                    posItem.DeleteACObject(databaseApp, false);
                }
                consumption.PlanningMRCons.DeleteACObject(databaseApp, false);
            }
        }

        public MRPResult DoStepLoad(DatabaseApp databaseApp, MRPResult mRPResult, bool doStepForward)
        {
            if (mRPResult.CurrentPlanningPhase >= MRPPlanningPhaseEnum.MaterialSelection && mRPResult.PlanningPosition == null)
            {
                mRPResult.PlanningPosition = GetCreatePlanningMRConsumptionModel(databaseApp, mRPResult.PlanningMR);
            }
            switch (mRPResult.CurrentPlanningPhase)
            {
                case MRPPlanningPhaseEnum.PlanDefinition:
                    break;
                case MRPPlanningPhaseEnum.MaterialSelection:
                    break;
                case MRPPlanningPhaseEnum.ConsumptionBased:
                    if (!doStepForward)
                    {
                        mRPResult.PlanningPosition = GetCreatePlanningMRConsumptionModel(databaseApp, mRPResult.PlanningMR, MRPProcedure.ConsumptionBased);
                    }
                    break;
                case MRPPlanningPhaseEnum.RequirementBased:
                    if (!doStepForward)
                    {
                        mRPResult.PlanningPosition = GetCreatePlanningMRConsumptionModel(databaseApp, mRPResult.PlanningMR, MRPProcedure.RequirementBased);
                    }
                    LoadExistingRequirementplanningMRPos(databaseApp, mRPResult.PlanningPosition);
                    break;
                case MRPPlanningPhaseEnum.FulfillmentProduction:
                    if (mRPResult.PlanningPosition != null)
                    {
                        foreach (var cm in mRPResult.PlanningPosition)
                        {
                            if (cm.FulfillmentProdOrderPartslist == null && cm.PlanningMRCons != null)
                            {
                                var pl = cm.PlanningMRCons.PlanningMRPos_PlanningMRCons
                                    .Where(p => p.ProdOrderPartslist != null)
                                    .Select(p => p.ProdOrderPartslist)
                                    .FirstOrDefault();
                                if (pl != null)
                                    cm.FulfillmentProdOrderPartslist = pl;
                            }
                        }
                    }
                    break;
                case MRPPlanningPhaseEnum.FulfillmentInOrder:
                    if (mRPResult.PlanningPosition != null)
                    {
                        foreach (var cm in mRPResult.PlanningPosition)
                        {
                            if (cm.FulfillmentInOrderPosition == null && cm.PlanningMRCons != null)
                            {
                                var pos = cm.PlanningMRCons.PlanningMRPos_PlanningMRCons
                                    .Where(p => p.InOrderPos != null)
                                    .Select(p => p.InOrderPos)
                                    .FirstOrDefault();
                                if (pos != null)
                                    cm.FulfillmentInOrderPosition = pos;
                            }
                        }
                    }
                    break;
                case MRPPlanningPhaseEnum.Finished:
                    break;
                default:
                    break;
            }

            return mRPResult;
        }



        public MRPResult DoPlanningBackward(DatabaseApp databaseApp, PlanningMR currentPlanningMR, MRPResult mRPResult, MRPPlanningPhaseEnum planningPhase, bool decreaseIndex = true)
        {
            if (decreaseIndex && currentPlanningMR.MRPPlanningPhase == planningPhase)
            {
                planningPhase = DecreaseIndex(planningPhase);
                currentPlanningMR.MRPPlanningPhase = planningPhase;
            }

            switch (planningPhase)
            {
                case MRPPlanningPhaseEnum.PlanDefinition:
                    break;
                case MRPPlanningPhaseEnum.MaterialSelection:
                    break;
                case MRPPlanningPhaseEnum.ConsumptionBased:
                    mRPResult.PlanningPosition = mRPResult
                       .PlanningPosition
                       .Where(c => c.PlanningMRCons.Material?.MRPProcedureIndex == (short)MRPProcedure.ConsumptionBased)
                       .ToList();
                    break;
                case MRPPlanningPhaseEnum.RequirementBased:
                    mRPResult.PlanningPosition =
                        mRPResult
                        .PlanningPosition
                        .Where(c => c.PlanningMRCons.Material != null && c.PlanningMRCons.Material.MRPProcedureIndex == (short)MRPProcedure.RequirementBased)
                        .ToList();
                    break;
                case MRPPlanningPhaseEnum.FulfillmentProduction:
                    break;
                case MRPPlanningPhaseEnum.FulfillmentInOrder:
                    break;
                case MRPPlanningPhaseEnum.Finished:
                    break;
                default:
                    break;
            }

            databaseApp.ACSaveChanges();
            return mRPResult;
        }

        #endregion

        #region Common

        public (DateTime planningMRFrom, DateTime planningMRTo) GetPlanningMRPeriod(PlanningMR planningMR)
        {
            DateTime planningMRFrom = DateTime.Now.Date;
            DateTime planningMRTo = planningMRFrom.AddDays(7);

            if (planningMR.RangeFrom != null)
            {
                planningMRFrom = planningMR.RangeFrom ?? DateTime.Now;
            }

            if (planningMR.RangeTo != null)
            {
                planningMRTo = planningMR.RangeTo ?? DateTime.Now;
            }

            return (planningMRFrom, planningMRTo);
        }

        public DateTime[] GetPlanningMRPeriodDates(PlanningMR planningMR)
        {
            List<DateTime> dates = new List<DateTime>();
            (DateTime planningMRFrom, DateTime planningMRTo) = GetPlanningMRPeriod(planningMR);
            planningMRFrom = planningMRFrom.Date;
            while (planningMRFrom < planningMRTo)
            {
                dates.Add(planningMRFrom);
                planningMRFrom = planningMRFrom.AddDays(1);
            }
            return dates.ToArray();
        }

        public void CreatePlanningMRCons(DatabaseApp databaseApp, PlanningMR planningMR)
        {
            List<Material> materials = databaseApp.Material.Where(c => c.MRPProcedureIndex > (short)MRPProcedure.None).ToList();
            DateTime consumptionDate = planningMR.RangeFrom ?? DateTime.Now.Date;
            foreach (Material material in materials)
            {
                PlanningMRCons planningMRCons = NewPlanningMRCons(databaseApp, planningMR, material, consumptionDate);
                SetInitialPlanningMRPos(databaseApp, planningMR, planningMRCons);
            }
        }

        public PlanningMRCons GetPlanningMRCons(DatabaseApp databaseApp, PlanningMR planningMR, string materialNo, DateTime consumptionDate)
        {
            return
                    planningMR
                    .PlanningMRCons_PlanningMR
                    .Where(c => c.Material.MaterialNo == materialNo && c.ConsumptionDate == consumptionDate)
                    .FirstOrDefault();
        }

        public PlanningMRCons NewPlanningMRCons(DatabaseApp databaseApp, PlanningMR planningMR, Material material, DateTime consumptionDate)
        {
            PlanningMRCons planningMRCons = PlanningMRCons.NewACObject(databaseApp, planningMR);
            planningMRCons.Material = material;
            planningMRCons.ConsumptionDate = consumptionDate;
            planningMR.PlanningMRCons_PlanningMR.Add(planningMRCons);
            return planningMRCons;
        }

        public void SetInitialPlanningMRPos(DatabaseApp databaseApp, PlanningMR planningMR, PlanningMRCons planningMRCons)
        {
            PlanningMRPos initalPlanningMRPos = GetInitialPlanningMRPos(databaseApp, planningMRCons, planningMRCons.ConsumptionDate);
            if (initalPlanningMRPos == null)
            {
                initalPlanningMRPos = NewInitialPlanningMRPos(databaseApp, planningMRCons, planningMRCons.ConsumptionDate);
                initalPlanningMRPos.Sequence = 1;
                planningMRCons.PlanningMRPos_PlanningMRCons.Add(initalPlanningMRPos);
            }
        }

        private PlanningMRPos GetInitialPlanningMRPos(DatabaseApp databaseApp, PlanningMRCons planningMRCons, DateTime consumptionDate)
        {
            PlanningMRPos initalPlanningMRPos =
                        planningMRCons
                        .PlanningMRPos_PlanningMRCons
                        .Where(c =>
                                    c.ExpectedBookingDate == consumptionDate
                                    && c.OutOrderPosID == null
                                    && c.ProdOrderPartslistPosID == null
                                    && c.PlanningMRProposalID == null
                                    && c.InOrderPosID == null
                                    && c.ProdOrderPartslistID == null
                        )
                        .OrderBy(c => c.ExpectedBookingDate)
                        .FirstOrDefault();
            return initalPlanningMRPos;
        }


        private void ShiftPlanningMRPosSequence(PlanningMRCons planningMRCons, int fromValue, int step)
        {
            PlanningMRPos[] items =
                planningMRCons
                .PlanningMRPos_PlanningMRCons
                .OrderBy(c => c.Sequence)
                .ToArray();

            foreach (var item in items)
            {
                if (item.Sequence > fromValue)
                {
                    item.Sequence += step;
                }
            }
        }

        private PlanningMRPos NewInitialPlanningMRPos(DatabaseApp databaseApp, PlanningMRCons planningMRCons, DateTime consumptionDate)
        {
            PlanningMRPos firstPlanningMRPos = PlanningMRPos.NewACObject(databaseApp, planningMRCons);
            firstPlanningMRPos.ExpectedBookingDate = consumptionDate;
            firstPlanningMRPos.StoreQuantityUOM = GetStartStockQuantity(planningMRCons.Material, consumptionDate);
            return firstPlanningMRPos;
        }

        private double GetStartStockQuantity(Material material, DateTime from)
        {
            double startStock = material.MaterialStock_Material.Select(c => c.StockQuantity).FirstOrDefault();
            MaterialHistory materialHistory =
                material
                .MaterialHistory_Material
                .Where(c =>
                    c.History.TimePeriodIndex == (short)GlobalApp.TimePeriods.Day
                    && c.History.BalanceDate <= from
                )
                .OrderByDescending(c => c.History.BalanceDate)
                .FirstOrDefault();

            if (materialHistory != null)
            {
                startStock = materialHistory.StockQuantity;
            }
            return startStock;
        }

        public List<ConsumptionModel> GetCreatePlanningMRConsumptionModel(DatabaseApp databaseApp, PlanningMR planningMR, MRPProcedure? planningProcedure = null)
        {
            List<ConsumptionModel> consumptionModels = new List<ConsumptionModel>();

            PlanningMRCons[] consumptions =
                    planningMR
                    .PlanningMRCons_PlanningMR
                    .Where(c => planningProcedure == null || c.Material.MRPProcedureIndex == (short)planningProcedure)
                    .ToArray();

            foreach (PlanningMRCons planningMRCons in consumptions)
            {
                ConsumptionModel consumptionModel = GetConsumptionModel(databaseApp, planningMR, planningMRCons.Material, planningMRCons.ConsumptionDate);
                consumptionModels.Add(consumptionModel);
            }

            consumptionModels =
                consumptionModels
                .OrderBy(c => c.PlanningMRCons.Material.MaterialNo)
                .ThenBy(c => c.PlanningMRCons.ConsumptionDate)
                .ToList();

            return consumptionModels;
        }


        public void SetDefaultRecipe(DatabaseApp databaseApp, ConsumptionModel consumptionModel)
        {
            List<Partslist> partslists =
                    databaseApp.Partslist
                    .Where(pl =>
                        pl.Material.MaterialNo == consumptionModel.PlanningMRCons.Material.MaterialNo
                        && pl.IsEnabled
                        && pl.DeleteDate == null
                    )
                    .OrderByDescending(c => c.PartslistVersion)
                    .ToList();
            SetDefaultRecipe(databaseApp, consumptionModel, partslists);
        }

        public void SetDefaultRecipe(DatabaseApp databaseApp, ConsumptionModel consumptionModel, List<Partslist> partslists)
        {
            consumptionModel.RecipeSourceList = partslists;

            if (consumptionModel.PlanningMRCons.DefaultPartslist != null)
            {
                consumptionModel.SelectedRecipeSource = consumptionModel.PlanningMRCons.DefaultPartslist;
                if (!consumptionModel.RecipeSourceList.Contains(consumptionModel.PlanningMRCons.DefaultPartslist))
                {
                    consumptionModel.RecipeSourceList.Add(consumptionModel.PlanningMRCons.DefaultPartslist);
                }
            }
            else
            {
                consumptionModel.SelectedRecipeSource = consumptionModel.RecipeSourceList.FirstOrDefault();
                consumptionModel.PlanningMRCons.DefaultPartslist = consumptionModel.SelectedRecipeSource;
            }

        }

        public MRPPlanningPhaseEnum IncreaseIndex(MRPPlanningPhaseEnum phase)
        {
            MRPPlanningPhaseEnum newPhase = phase;
            if (newPhase < MRPPlanningPhaseEnum.Finished)
            {
                int phaseIndex = (int)newPhase;
                phaseIndex++;
                newPhase = (MRPPlanningPhaseEnum)phaseIndex;
            }
            return newPhase;
        }

        public MRPPlanningPhaseEnum DecreaseIndex(MRPPlanningPhaseEnum phase)
        {
            MRPPlanningPhaseEnum newPhase = phase;
            if (newPhase > MRPPlanningPhaseEnum.PlanDefinition)
            {
                int phaseIndex = (int)newPhase;
                phaseIndex--;
                newPhase = (MRPPlanningPhaseEnum)phaseIndex;
            }
            return newPhase;
        }

        #endregion

        #region Consumption

        public List<PlanningMRItem<double>> CalculateMaterialConsumptions(DatabaseApp databaseApp, DateTime[] consumptionDates, Material[] materials)
        {
            List<PlanningMRItem<double>> result = new List<PlanningMRItem<double>>();
            foreach (DateTime consumptionDate in consumptionDates.ToArray())
            {
                foreach (Material material in materials)
                {
                    double consumptionQuantity = CalculateMaterialConsumption(databaseApp, material.MaterialNo, consumptionDate, consumptionDate.AddDays(1));
                    if (consumptionQuantity > 0.1)
                    {
                        PlanningMRItem<double> planningMRItem = new PlanningMRItem<double>
                        {
                            ConsumptionDate = consumptionDate,
                            Material = material,
                            Item = consumptionQuantity
                        };
                        result.Add(planningMRItem);
                    }
                }
            }

            return result;
        }

        private List<ConsumptionModel> CalculateByConsumption(DatabaseApp databaseApp, MRPResult mRPResult, List<ConsumptionModel> byConsumption)
        {
            List<ConsumptionModel> newByConsumption = new List<ConsumptionModel>();

            DateTime[] consumptionDates = GetPlanningMRPeriodDates(mRPResult.PlanningMR);
            Material[] materials = byConsumption.Select(c => c.PlanningMRCons.Material).GroupBy(c => c.MaterialNo).Select(g => g.First()).ToArray();
            List<PlanningMRItem<double>> consumptions = CalculateMaterialConsumptions(databaseApp, consumptionDates, materials);

            foreach (PlanningMRItem<double> consumption in consumptions)
            {
                ConsumptionModel consumptionModel = GetConsumptionModel(databaseApp, mRPResult.PlanningMR, consumption.Material, consumption.ConsumptionDate);
                consumptionModel.PlanningMRCons.EstimatedQuantityUOM = consumption.Item;
                newByConsumption.Add(consumptionModel);
            }

            List<ConsumptionModel> byConsumptionForDelete =
                byConsumption
                .Where(c => !newByConsumption.Select(x => x.PlanningMRCons.PlanningMRConsID).Contains(c.PlanningMRCons.PlanningMRConsID))
                .ToList();

            foreach (var forDelete in byConsumptionForDelete)
            {
                System.Diagnostics.Debugger.Break();
                DeleteConsumption(databaseApp, forDelete, mRPResult.PlanningMR);
            }

            newByConsumption = newByConsumption.OrderBy(c => c.PlanningMRCons.Material.MaterialNo).ThenBy(c => c.PlanningMRCons.ConsumptionDate).ToList();

            return newByConsumption;
        }

        public ConsumptionModel GetConsumptionModel(DatabaseApp databaseApp, PlanningMR planningMR, Material material, DateTime consumptionDate)
        {
            PlanningMRCons planningMRCons = GetPlanningMRCons(databaseApp, planningMR, material.MaterialNo, consumptionDate);
            if (planningMRCons == null)
            {
                planningMRCons = NewPlanningMRCons(databaseApp, planningMR, material, consumptionDate);
            }
            SetInitialPlanningMRPos(databaseApp, planningMR, planningMRCons);
            ConsumptionModel consumptionModel = new ConsumptionModel
            {
                PlanningMRCons = planningMRCons,
            };
            SetDefaultRecipe(databaseApp, consumptionModel);
            consumptionModel.MRPProcedureEnumValue = consumptionModel.PlanningMRCons.Material.MRPProcedure;

            consumptionModel.MRPProcedure = databaseApp.MRPProcedureList.Where(c => ((short)c.Value) == (short)consumptionModel.PlanningMRCons.Material.MRPProcedure).Select(c => c.ACCaption).FirstOrDefault();
            return consumptionModel;
        }

        public void DeleteConsumption(DatabaseApp databaseApp, ConsumptionModel consumptionModel, PlanningMR planningMR)
        {
            if (consumptionModel != null && consumptionModel.PlanningMRCons != null)
            {
                foreach (PlanningMRPos planningMRPos in consumptionModel.PlanningMRCons.PlanningMRPos_PlanningMRCons.ToList())
                {
                    planningMRPos.DeleteACObject(databaseApp, false);
                }
                planningMR.PlanningMRCons_PlanningMR.Remove(consumptionModel.PlanningMRCons);
                consumptionModel.PlanningMRCons.DeleteACObject(databaseApp, false);
            }
        }

        private double CalculateMaterialConsumption(DatabaseApp databaseApp, string materialNo, DateTime rangeFrom, DateTime rangeTo)
        {
            double estimatedQuantity = 0;

            FacilityBooking lastBooking =
                databaseApp
                .FacilityBooking
                .Where(c => c.OutwardMaterial != null && c.OutwardMaterial.MaterialNo == materialNo)
                .OrderByDescending(c => c.InsertDate)
                .FirstOrDefault();

            if (lastBooking != null)
            {
                DateTime dateTime = lastBooking.InsertDate.Date;
                DateTime rangeFromV1 = GetPreviousWeekday(dateTime, rangeFrom.DayOfWeek);
                DateTime rangeToV1 = rangeFromV1.Add(rangeTo - rangeFrom);

                double estimatedQuantity1 = GetExtimatedConsumption(databaseApp, materialNo, rangeFromV1, rangeToV1);
                double estimatedQuantity2 = GetExtimatedConsumption(databaseApp, materialNo, rangeFromV1.AddMonths(-1), rangeToV1.AddMonths(-1));
                double estimatedQuantity3 = GetExtimatedConsumption(databaseApp, materialNo, rangeFromV1.AddMonths(-2), rangeToV1.AddMonths(-2));
                estimatedQuantity = new double[] { estimatedQuantity1, estimatedQuantity2, estimatedQuantity3 }.Average();
            }

            return estimatedQuantity;
        }

        public DateTime GetPreviousWeekday(DateTime startDate, DayOfWeek targetDay)
        {
            int daysToAdd = ((int)targetDay - (int)startDate.DayOfWeek + 7) % 7;
            daysToAdd = daysToAdd == 0 ? 7 : daysToAdd;
            return startDate.AddDays(-daysToAdd);
        }

        private double GetExtimatedConsumption(DatabaseApp databaseApp, string materialNo, DateTime rangeFrom, DateTime rangeTo)
        {
            return
                databaseApp
                .FacilityBookingCharge
                .Where(c =>
                    c.OutwardMaterial != null && c.OutwardMaterial.MaterialNo == materialNo
                    && c.InsertDate >= rangeFrom
                    && c.InsertDate < rangeTo
                    )
                .Select(c => c.OutwardQuantityUOM)
                .DefaultIfEmpty()
                .Sum();
        }

        private void CalculateByRequirements(DatabaseApp databaseApp, List<ConsumptionModel> byConsumption)
        {
            foreach (ConsumptionModel consumption in byConsumption)
            {
                PlanningMRCons planningMRCons = consumption.PlanningMRCons;
                List<PlanningMRPos> planningMRPosList =
                    planningMRCons
                    .PlanningMRPos_PlanningMRCons
                    .Where(c => c.OutOrderPosID != null || c.ProdOrderPartslistPosID != null)
                    .ToList();

                planningMRCons.ReqCorrectionQuantityUOM = 0;
                foreach (PlanningMRPos planningMRPos in planningMRPosList)
                {
                    // DifferenceQuantityUOM is negative when amount is not reached
                    if (planningMRPos.OutOrderPos != null)
                    {
                        planningMRCons.ReqCorrectionQuantityUOM -= planningMRPos.OutOrderPos.DifferenceQuantityUOM;
                    }
                    else if (planningMRPos.ProdOrderPartslistPos != null)
                    {
                        planningMRCons.ReqCorrectionQuantityUOM -= planningMRPos.ProdOrderPartslistPos.DifferenceQuantityUOM;
                    }
                }

                planningMRCons.RequiredQuantityUOM = planningMRCons.EstimatedQuantityUOM - planningMRCons.ReqCorrectionQuantityUOM;
            }
        }

        #endregion

        #region Requirements

        public List<PlanningMRItem<PlanningMRRequirements>> GetRequirements(DatabaseApp databaseApp, PlanningMR planningMR, List<ConsumptionModel> byRequirements)
        {
            List<PlanningMRItem<PlanningMRRequirements>> requirements = new List<PlanningMRItem<PlanningMRRequirements>>();

            (DateTime planningMRFrom, DateTime planningMRTo) = GetPlanningMRPeriod(planningMR);
            Material[] materials = byRequirements.Select(c => c.PlanningMRCons.Material).GroupBy(c => c.MaterialNo).Select(g => g.First()).ToArray();

            foreach (Material material in materials)
            {
                Dictionary<DateTime, List<OutOrderPos>> outOrderPositions = GetOutOrderPosInTimeFrame(databaseApp, material.MaterialNo, planningMRFrom, planningMRTo);
                Dictionary<DateTime, List<ProdOrderPartslistPos>> components = GetProdOrderComponentsInTimeFrame(databaseApp, material.MaterialNo, planningMRFrom, planningMRTo);

                DateTime consumptionDate = planningMRFrom.Date;
                while (consumptionDate < planningMRTo.Date)
                {
                    bool haveOutOrder = outOrderPositions.ContainsKey(consumptionDate) && outOrderPositions[consumptionDate].Count > 0;
                    bool haveComponents = components.ContainsKey(consumptionDate) && components[consumptionDate].Count > 0;

                    if (haveOutOrder || haveComponents)
                    {
                        List<OutOrderPos> outOrderList = outOrderPositions.ContainsKey(consumptionDate) ? outOrderPositions[consumptionDate] : new List<OutOrderPos>();
                        List<ProdOrderPartslistPos> componentList = components.ContainsKey(consumptionDate) ? components[consumptionDate] : new List<ProdOrderPartslistPos>();

                        PlanningMRItem<PlanningMRRequirements> requirement = new PlanningMRItem<PlanningMRRequirements>
                        {
                            ConsumptionDate = consumptionDate,
                            Material = material,
                            Item = new PlanningMRRequirements
                            {
                                OutOrderPosList = outOrderList,
                                Components = componentList
                            }
                        };

                        requirements.Add(requirement);
                    }
                    consumptionDate = consumptionDate.AddDays(1);
                }
            }

            return requirements;
        }

        /// <summary>
        ///
        /// </summary>
        /// <param name="databaseApp"></param>
        /// <param name="mRPResult"></param>
        /// <param name="byRequirements"></param>
        /// <param name="isFirstLoad"></param>
        private List<ConsumptionModel> CalculateMaterialsByRequirements(DatabaseApp databaseApp, MRPResult mRPResult, List<ConsumptionModel> byRequirements)
        {
            List<ConsumptionModel> newByRequirements = new List<ConsumptionModel>();

            List<PlanningMRItem<PlanningMRRequirements>> requirements = GetRequirements(databaseApp, mRPResult.PlanningMR, byRequirements);
            foreach (PlanningMRItem<PlanningMRRequirements> requirement in requirements)
            {
                ConsumptionModel consumption = GetConsumptionModel(databaseApp, mRPResult.PlanningMR, requirement.Material, requirement.ConsumptionDate);
                newByRequirements.Add(consumption);
                PlanningMRPos tempPos = consumption.PlanningMRCons.PlanningMRPos_PlanningMRCons
                    .OrderByDescending(c => c.Sequence)
                    .FirstOrDefault() ?? GetInitialPlanningMRPos(databaseApp, consumption.PlanningMRCons, requirement.ConsumptionDate);
                foreach (OutOrderPos outOrderPos in requirement.Item.OutOrderPosList)
                {
                    if (outOrderPos.PlanningMRPos_OutOrderPos.Any())
                        continue;
                    tempPos = NewPlanningMRPos(databaseApp, consumption.PlanningMRCons, tempPos, outOrderPos, null);
                }
                foreach (ProdOrderPartslistPos component in requirement.Item.Components)
                {
                    if (component.PlanningMRPos_ProdOrderPartslistPos.Any())
                        continue;
                    tempPos = NewPlanningMRPos(databaseApp, consumption.PlanningMRCons, tempPos, null, component);
                }
            }

            List<ConsumptionModel> byRequierementsToDelete =
                byRequirements
                .Where(c => !newByRequirements.Select(x => x.PlanningMRCons.PlanningMRConsID).Contains(c.PlanningMRCons.PlanningMRConsID))
                .ToList();

            foreach (var forDelete in byRequierementsToDelete)
            {
                System.Diagnostics.Debugger.Break();
                DeleteConsumption(databaseApp, forDelete, mRPResult.PlanningMR);
            }

            newByRequirements = newByRequirements.OrderBy(c => c.PlanningMRCons.Material.MaterialNo).ThenBy(c => c.PlanningMRCons.ConsumptionDate).ToList();

            return newByRequirements;
        }

        public void LoadExistingRequirementplanningMRPos(DatabaseApp databaseApp, List<ConsumptionModel> byRequirements)
        {
            foreach (ConsumptionModel requirement in byRequirements)
            {
                LoadExistingRequirementplanningMRPos(databaseApp, requirement);
            }
        }

        private void LoadExistingRequirementplanningMRPos(DatabaseApp databaseApp, ConsumptionModel requirement)
        {
            List<PlanningMRPos> items = requirement.PlanningMRCons.PlanningMRPos_PlanningMRCons.ToList();
            foreach (PlanningMRPos item in items)
            {
                if (item.OutOrderPos != null)
                {
                    requirement.OutOrderPosList.Add(item.OutOrderPos);
                }
                else if (item.ProdOrderPartslistPos != null)
                {
                    requirement.ComponentList.Add(item.ProdOrderPartslistPos);
                }
            }
        }

        public Dictionary<DateTime, List<OutOrderPos>> GetOutOrderPosInTimeFrame(DatabaseApp databaseApp, string materialNo, DateTime? from, DateTime? to)
        {
            IEnumerable<OutOrderPos> outOrderLines =
                                 databaseApp
                                 .OutOrderPos
                                 .Where(c =>
                                         c.Material.MaterialNo == materialNo
                                         && (from == null || c.OutOrder.TargetDeliveryDate >= from)
                                         && (to == null || c.OutOrder.TargetDeliveryDate < to)
                                         && c.OutOrder.MDOutOrderState.MDOutOrderStateIndex < (short)MDInOrderState.InOrderStates.Completed
                                         && c.MDOutOrderPlanState.MDOutOrderPlanStateIndex < (short)MDInOrderPosState.InOrderPosStates.Completed
                                         && (c.ActualQuantityUOM - c.TargetQuantityUOM) < 0
                                         && !c.PlanningMRPos_OutOrderPos.Any() // not included in any plan
                                     )
                                 .OrderBy(c => c.OutOrder.OutOrderDate)
                                 .ThenBy(c => c.Sequence)
                                 .AsEnumerable();


            return outOrderLines.GroupBy(c => c.OutOrder.TargetDeliveryDate.Date)
                               .ToDictionary(
                                   g => g.Key,
                                   g => g.ToList()
                               );
        }
        public Dictionary<DateTime, List<ProdOrderPartslistPos>> GetProdOrderComponentsInTimeFrame(DatabaseApp databaseApp, string materialNo, DateTime? from, DateTime? to)
        {
            IEnumerable<ProdOrderPartslistPos> components =
                  databaseApp
                  .ProdOrderPartslistPos
                  .Where(c =>
                          c.Material.MaterialNo == materialNo
                          && c.ProdOrderPartslist.TargetDeliveryDate != null
                          && (from == null || c.ProdOrderPartslist.TargetDeliveryDate >= from)
                          && (to == null || c.ProdOrderPartslist.TargetDeliveryDate < to)
                          && c.ProdOrderPartslist.ProdOrder.MDProdOrderState.MDProdOrderStateIndex < (short)MDProdOrderState.ProdOrderStates.ProdFinished
                          && c.ProdOrderPartslist.MDProdOrderState.MDProdOrderStateIndex < (short)MDProdOrderState.ProdOrderStates.ProdFinished
                          && c.MDProdOrderPartslistPosState.MDProdOrderPartslistPosStateIndex < (short)MDProdOrderPartslistPosState.ProdOrderPartslistPosStates.Completed
                          && (c.ActualQuantityUOM - c.TargetQuantityUOM) < 0
                          && !c.PlanningMRPos_ProdOrderPartslistPos.Any() // not included in any plan
                  )
                  .AsEnumerable();

            return components.GroupBy(c => c.ProdOrderPartslist.TargetDeliveryDate.Value.Date)
                               .ToDictionary(
                                   g => g.Key,
                                   g => g.ToList()
                               );
        }

        private PlanningMRPos NewPlanningMRPos(DatabaseApp databaseApp, PlanningMRCons consumption, PlanningMRPos lastMrPos, OutOrderPos outOrderPos, ProdOrderPartslistPos component)
        {
            PlanningMRPos planningMRPos = PlanningMRPos.NewACObject(databaseApp, consumption);

            if (outOrderPos != null)
            {
                planningMRPos.OutOrderPos = outOrderPos;
                planningMRPos.StoreQuantityUOM = lastMrPos.StoreQuantityUOM - outOrderPos.DifferenceQuantityUOM;
            }
            else if (component != null)
            {
                planningMRPos.ProdOrderPartslistPos = component;
                planningMRPos.StoreQuantityUOM = lastMrPos.StoreQuantityUOM - component.DifferenceQuantityUOM;
            }

            planningMRPos.Sequence = lastMrPos.Sequence + 1;

            consumption.PlanningMRPos_PlanningMRCons.Add(planningMRPos);

            return planningMRPos;
        }

        #endregion

        #region Fulfillment

        public MRPResult DoFulfillmentProduction(DatabaseApp databaseApp, ACProdOrderManager prodOrderManager, MRPResult mRPResult)
        {
            List<ConsumptionModel> itemsMaterialForProduction =
                mRPResult
                .PlanningPosition
                .Where(c => c.SelectedRecipeSource != null && c.SelectedRecipeSource.IsEnabled)
                .OrderBy(c => c.PlanningMRCons.ConsumptionDate)
                .ToList();

            List<ConsumptionModel> itemsForProduction = new List<ConsumptionModel>();
            foreach (ConsumptionModel consumptionModel in itemsMaterialForProduction)
            {
                double requiredQuantityUOM = Math.Abs(consumptionModel.PlanningMRCons.RequiredQuantityUOM) + consumptionModel.PlanningMRCons.EstimatedQuantityUOM;
                if (requiredQuantityUOM > 0)
                {
                    itemsForProduction.Add(consumptionModel);
                }
            }

            List<ProdOrderPartslist> expandedPartslists = new List<ProdOrderPartslist>();

            foreach (ConsumptionModel consumptionModel in itemsForProduction)
            {
                double requiredQuantityUOM = Math.Abs(consumptionModel.PlanningMRCons.RequiredQuantityUOM) + consumptionModel.PlanningMRCons.EstimatedQuantityUOM;

                string prodOrderNo = Root.NoManager.GetNewNo(Database, typeof(ProdOrder), ProdOrder.NoColumnName, ProdOrder.FormatNewNo, this);
                ProdOrder prodOrder = ProdOrder.NewACObject(databaseApp, null, prodOrderNo);
                (PlanningMRProposal planningMRProposal, ProdOrderPartslist prodOrderPartslist) = GetPresentProdOrderPartslistPlanning(consumptionModel);
                Msg msg = null;

                if (prodOrderPartslist == null)
                {
                    msg = prodOrderManager.PartslistAdd(databaseApp, prodOrder, consumptionModel.PlanningMRCons.DefaultPartslist, 1, requiredQuantityUOM, out prodOrderPartslist);
                    // will be earliest date in the planningMR period, but can be used for later period in MR planning period
                    prodOrderPartslist.TargetDeliveryDate = consumptionModel.PlanningMRCons.ConsumptionDate;
                }
                else
                {
                    double currentQuantity = prodOrderPartslist.TargetQuantity;
                    currentQuantity += requiredQuantityUOM;
                    msg = prodOrderManager.ProdOrderPartslistChangeTargetQuantity(databaseApp, prodOrderPartslist, currentQuantity);
                }

                if (msg == null || msg.IsSucceded())
                {

                    PlanningMRPos lastPlanningPos = consumptionModel.PlanningMRCons.PlanningMRPos_PlanningMRCons
                        .OrderByDescending(c => c.Sequence)
                        .FirstOrDefault() ?? GetInitialPlanningMRPos(databaseApp, consumptionModel.PlanningMRCons, consumptionModel.PlanningMRCons.ConsumptionDate);

                    if(planningMRProposal == null)
                    {
                        planningMRProposal = NewPlanningMRProposal(databaseApp, consumptionModel.PlanningMRCons, prodOrderPartslist, null);
                    }
                    AddPartslistProposalAndPos(databaseApp, prodOrderPartslist, consumptionModel.PlanningMRCons, lastPlanningPos, planningMRProposal);
                    List<ProdOrderPartslist> expandedPartslist = ExpandProdOrderPartslist(databaseApp, prodOrderManager, prodOrderPartslist);
                    expandedPartslists.AddRange(expandedPartslist);
                    consumptionModel.FulfillmentProdOrderPartslist = prodOrderPartslist;

                }
                else
                {
                    mRPResult.Msg.AddDetailMessage(msg);
                }

                MsgWithDetails saveResult = databaseApp.ACSaveChanges();
                if (saveResult != null && !saveResult.IsSucceded())
                {
                    mRPResult.Msg.AddDetailMessage(saveResult);
                }
            }

            return mRPResult;
        }

        private (PlanningMRProposal planningMRProposal, ProdOrderPartslist prodOrderPartslist) GetPresentProdOrderPartslistPlanning(ConsumptionModel consumptionModel)
        {
            PlanningMRProposal planningMRProposal = null;
            ProdOrderPartslist prodOrderPartslist = null;

            var query =
                consumptionModel
                .PlanningMRCons
                .PlanningMRPos_PlanningMRCons
                .Where(c =>
                    c.ProdOrderPartslist.PartslistID == consumptionModel.SelectedRecipeSource.PartslistID
                    && c.PlanningMRCons.ConsumptionDate == consumptionModel.PlanningMRCons.ConsumptionDate
                    && c.ProdOrderPartslist != null
                );


            if(query.Any())
            {
                PlanningMRPos planningMRPos = query.FirstOrDefault();
                planningMRProposal = planningMRPos.PlanningMRProposal;
                prodOrderPartslist = planningMRPos.ProdOrderPartslist;
            }

            return (planningMRProposal, prodOrderPartslist);
        }

        private List<ProdOrderPartslist> ExpandProdOrderPartslist(DatabaseApp databaseApp, ACProdOrderManager prodOrderManager, ProdOrderPartslist prodOrderPartslist)
        {
            List<ProdOrderPartslist> expandedPartslists = new List<ProdOrderPartslist>();

            ProdOrder prodOrder = prodOrderPartslist.ProdOrder;
            // 1.0 make BOM - create partslists
            double treeQuantityRatio = prodOrderPartslist.TargetQuantity / prodOrderPartslist.Partslist.TargetQuantityUOM;
            PartslistExpand rootPartslistExpand = new PartslistExpand(prodOrderPartslist.Partslist, 1, treeQuantityRatio);
            rootPartslistExpand.IsChecked = true;
            rootPartslistExpand.LoadTree();

            // 2.0 Extract suggestion
            List<ExpandResult> treeResult = rootPartslistExpand.BuildTreeList();
            treeResult =
                treeResult
                .Where(x =>
                    x.Item.IsChecked
                    && x.Item.IsEnabled)
                .OrderByDescending(x => x.TreeVersion)
                .ToList();

            int sn = 0;
            foreach (ExpandResult expand in treeResult)
            {
                sn++;
                PartslistExpand partslistExpand = expand.Item as PartslistExpand;
                ProdOrderPartslist pl = prodOrder.ProdOrderPartslist_ProdOrder.FirstOrDefault(c => c.PartslistID == partslistExpand.Partslist.PartslistID);
                if (pl == null)
                {
                    prodOrderManager.PartslistAdd(databaseApp, prodOrder, partslistExpand.Partslist, sn, partslistExpand.TargetQuantityUOM, out pl);
                    if (pl != null)
                    {
                        pl.Sequence = sn;
                        pl.TargetDeliveryDate = prodOrderPartslist.TargetDeliveryDate;
                        expandedPartslists.Add(pl);
                    }
                }
            }
            prodOrderManager.ConnectSourceProdOrderPartslist(prodOrder);
            prodOrderManager.CorrectSortOrder(prodOrder);

            return expandedPartslists;
        }

        private void AddPartslistProposalAndPos(DatabaseApp databaseApp, ProdOrderPartslist prodOrderPartslist, PlanningMRCons planningMRCons, PlanningMRPos previousPlanningPos, PlanningMRProposal planningMRProposal)
        {
            if (previousPlanningPos == null)
            {
                previousPlanningPos = planningMRCons.PlanningMRPos_PlanningMRCons
                    .OrderByDescending(c => c.Sequence)
                    .FirstOrDefault();
            }

            PlanningMRPos planningMRPos = PlanningMRPos.NewACObject(databaseApp, null);
            planningMRPos.PlanningMRCons = planningMRCons;
            planningMRPos.StoreQuantityUOM = (previousPlanningPos != null ? previousPlanningPos.StoreQuantityUOM : 0) + prodOrderPartslist.TargetQuantity;
            planningMRPos.PlanningMRProposal = planningMRProposal;
            planningMRPos.ProdOrderPartslist = prodOrderPartslist;
            planningMRPos.ExpectedBookingDate = prodOrderPartslist.TargetDeliveryDate;
            planningMRPos.Sequence = (previousPlanningPos != null ? previousPlanningPos.Sequence : 0) + 1;
            planningMRCons.PlanningMRPos_PlanningMRCons.Add(planningMRPos);
        }

        private PlanningMRProposal NewPlanningMRProposal(DatabaseApp databaseApp, PlanningMRCons planningMRCons, ProdOrderPartslist prodOrderPartslist, InOrderPos inOrderPos)
        {
            PlanningMRProposal planningMRProposal = PlanningMRProposal.NewACObject(databaseApp, null);
            planningMRProposal.PlanningMR = planningMRCons.PlanningMR;
            if(prodOrderPartslist != null)
            {
                planningMRProposal.ProdOrder = prodOrderPartslist.ProdOrder;
                planningMRProposal.ProdOrderPartslist = prodOrderPartslist;
            }
            else if(inOrderPos != null)
            {
                planningMRProposal.InOrder = inOrderPos.InOrder;
            }

            return planningMRProposal;

        }

        private void AddInOrderProposalAndPos(DatabaseApp databaseApp, InOrderPos inOrderPos, PlanningMRCons planningMRCons, PlanningMRPos previousPlanningPos)
        {
            if (previousPlanningPos == null)
            {
                previousPlanningPos = planningMRCons.PlanningMRPos_PlanningMRCons
                    .OrderByDescending(c => c.Sequence)
                    .FirstOrDefault();
            }

            PlanningMRProposal planningMRProposal = planningMRCons.PlanningMR.PlanningMRProposal_PlanningMR
                .FirstOrDefault(p => p.InOrder == inOrderPos.InOrder);
            if (planningMRProposal == null)
            {
                planningMRProposal = PlanningMRProposal.NewACObject(databaseApp, null);
                planningMRProposal.PlanningMR = planningMRCons.PlanningMR;
                planningMRProposal.InOrder = inOrderPos.InOrder;
                planningMRCons.PlanningMR.PlanningMRProposal_PlanningMR.Add(planningMRProposal);
            }

            PlanningMRPos planningMRPos = PlanningMRPos.NewACObject(databaseApp, null);
            planningMRPos.PlanningMRCons = planningMRCons;

            planningMRPos.StoreQuantityUOM = (previousPlanningPos != null ? previousPlanningPos.StoreQuantityUOM : 0) + inOrderPos.TargetQuantity;
            planningMRPos.PlanningMRProposal = planningMRProposal;
            planningMRPos.InOrderPos = inOrderPos;
            planningMRPos.ExpectedBookingDate = inOrderPos.TargetDeliveryDate;
            planningMRPos.Sequence = (previousPlanningPos != null ? previousPlanningPos.Sequence : 0) + 1;
            planningMRCons.PlanningMRPos_PlanningMRCons.Add(planningMRPos);
        }

        public MRPResult DoFulfillmentInOrder(DatabaseApp databaseApp, ACProdOrderManager prodOrderManager, MRPResult mRPResult)
        {
            if (mRPResult == null || mRPResult.PlanningMR == null)
                return mRPResult;

            if (mRPResult.PlanningPosition == null)
            {
                mRPResult.PlanningPosition = GetCreatePlanningMRConsumptionModel(databaseApp, mRPResult.PlanningMR);
            }

            InOrder defaultInOrder = GetDefaultInOrder(databaseApp, mRPResult);

            // 1. Direct demands in PlanningPosition without recipe and not intermediate (trading goods / direct materials)
            List<ConsumptionModel> directPurchaseItems = mRPResult
                .PlanningPosition
                .Where(c => c.PlanningMRCons?.Material != null
                            && !c.PlanningMRCons.Material.IsIntermediate
                            && (c.SelectedRecipeSource == null || !c.SelectedRecipeSource.IsEnabled)
                            && (c.PlanningMRCons.Material.Partslist_Material == null || !c.PlanningMRCons.Material.Partslist_Material.Any(pl => pl.IsEnabled && pl.DeleteDate == null)))
                .OrderBy(c => c.PlanningMRCons.ConsumptionDate)
                .ToList();

            foreach (ConsumptionModel consumptionModel in directPurchaseItems)
            {
                Material material = consumptionModel.PlanningMRCons.Material;
                double requiredQuantityUOM = Math.Abs(consumptionModel.PlanningMRCons.RequiredQuantityUOM) + consumptionModel.PlanningMRCons.EstimatedQuantityUOM;
                if (requiredQuantityUOM <= 0)
                    continue;

                double currentStock = GetStartStockQuantity(material, consumptionModel.PlanningMRCons.ConsumptionDate);
                double deficit = requiredQuantityUOM - currentStock;
                if (deficit <= 0)
                    continue;

                bool isNew = false;
                (PlanningMRProposal planningMRProposal, InOrderPos inOrderPos) = GetPresentInOrderPosPlanning(consumptionModel);
                if (inOrderPos == null)
                {
                    inOrderPos = InOrderPos.NewACObject(databaseApp, defaultInOrder);
                    inOrderPos.Material = material;
                    inOrderPos.TargetQuantityUOM = deficit;
                    inOrderPos.TargetQuantity = deficit;
                    inOrderPos.TargetDeliveryDate = consumptionModel.PlanningMRCons.ConsumptionDate;
                    isNew = true;
                }
                else
                {
                    inOrderPos.TargetQuantityUOM = deficit;
                    inOrderPos.TargetQuantity = deficit;
                }

                if (isNew)
                {
                    PlanningMRPos lastPlanningPos = consumptionModel.PlanningMRCons.PlanningMRPos_PlanningMRCons
                        .OrderByDescending(c => c.Sequence)
                        .FirstOrDefault() ?? GetInitialPlanningMRPos(databaseApp, consumptionModel.PlanningMRCons, consumptionModel.PlanningMRCons.ConsumptionDate);

                    AddInOrderProposalAndPos(databaseApp, inOrderPos, consumptionModel.PlanningMRCons, lastPlanningPos);
                }

                consumptionModel.FulfillmentInOrderPosition = inOrderPos;
            }

            // 2. Components of work orders (ProdOrder) generated in FulfillmentProduction
            var planProdOrderIds = mRPResult.PlanningMR.PlanningMRProposal_PlanningMR
                .Where(p => p.ProdOrderID != null)
                .Select(p => p.ProdOrderID.Value)
                .Distinct()
                .ToList();

            if (planProdOrderIds.Any())
            {
                var componentPositions = databaseApp.ProdOrderPartslistPos
                    .Where(p => p.ProdOrderPartslist != null
                                && planProdOrderIds.Contains(p.ProdOrderPartslist.ProdOrderID)
                                && p.MaterialPosTypeIndex == (short)GlobalApp.MaterialPosTypes.OutwardRoot
                                && p.Material != null)
                    .ToList();

                // Exclude intermediates (Material.IsIntermediate == true) and materials with enabled recipes
                var purchasableComponents = componentPositions
                    .Where(p => !p.Material.IsIntermediate
                                && (p.Material.Partslist_Material == null || !p.Material.Partslist_Material.Any(pl => pl.IsEnabled && pl.DeleteDate == null)))
                    .ToList();

                var componentGroups = purchasableComponents
                    .GroupBy(p => new
                    {
                        p.MaterialID,
                        DeliveryDate =  p.ProdOrderPartslist.TargetDeliveryDate?.Date ?? mRPResult.PlanningMR.RangeFrom?.Date ?? DateTime.Today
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

                    ConsumptionModel consumptionModel = mRPResult.PlanningPosition
                        .FirstOrDefault(c => c.PlanningMRCons?.MaterialID == material.MaterialID && c.PlanningMRCons.ConsumptionDate == consumptionDate);

                    if (consumptionModel == null)
                    {
                        consumptionModel = GetConsumptionModel(databaseApp, mRPResult.PlanningMR, material, consumptionDate);
                        mRPResult.PlanningPosition.Add(consumptionModel);
                    }

                    consumptionModel.PlanningMRCons.RequiredQuantityUOM = -totalNeeded;
                    consumptionModel.RequiredQuantity = deficit;

                    bool isNew = false;
                    (PlanningMRProposal planningMRProposal, InOrderPos inOrderPos) = GetPresentInOrderPosPlanning(consumptionModel);
                    if (inOrderPos == null)
                    {
                        inOrderPos = InOrderPos.NewACObject(databaseApp, defaultInOrder);
                        inOrderPos.Material = material;
                        inOrderPos.TargetQuantityUOM = deficit;
                        inOrderPos.TargetQuantity = deficit;
                        inOrderPos.TargetDeliveryDate = consumptionDate;
                        isNew = true;
                    }
                    else
                    {
                        inOrderPos.TargetQuantityUOM = deficit;
                        inOrderPos.TargetQuantity = deficit;
                    }

                    if (isNew)
                    {
                        PlanningMRPos lastPlanningPos = consumptionModel.PlanningMRCons.PlanningMRPos_PlanningMRCons
                            .OrderByDescending(c => c.Sequence)
                            .FirstOrDefault() ?? GetInitialPlanningMRPos(databaseApp, consumptionModel.PlanningMRCons, consumptionDate);

                        AddInOrderProposalAndPos(databaseApp, inOrderPos, consumptionModel.PlanningMRCons, lastPlanningPos);
                    }

                    consumptionModel.FulfillmentInOrderPosition = inOrderPos;
                }
            }

            MsgWithDetails saveResult = databaseApp.ACSaveChanges();
            if (saveResult != null && !saveResult.IsSucceded())
            {
                mRPResult.Msg.AddDetailMessage(saveResult);
            }

            return mRPResult;
        }


        public InOrder GetDefaultInOrder(DatabaseApp databaseApp, MRPResult mRPResult)
        {
            if (mRPResult.NotDetectedPartnerInOrder == null)
            {
                string inOrderNo = Root.NoManager.GetNewNo(Database, typeof(InOrder), InOrder.NoColumnName, InOrder.FormatNewNo, this);
                mRPResult.NotDetectedPartnerInOrder = InOrder.NewACObject(databaseApp, null, inOrderNo);
                mRPResult.NotDetectedPartnerInOrder.InOrderDate = DateTime.Now;
                mRPResult.NotDetectedPartnerInOrder.DistributorOrderNo = "";
                mRPResult.NotDetectedPartnerInOrder.TargetDeliveryDate = mRPResult.NotDetectedPartnerInOrder.InOrderDate;

                // The InOrder requires a distributor (FK_InOrder_CompanyID). Pick a fallback company
                // because the wizard creates the order without a partner selection (ported from the
                // mrp-playground fallback cascade): IsDistributor first, then IsCustomer, then any
                // company already used on orders, then any company at all. The planner can change
                // the distributor in the purchase dialog afterwards.
                Guid? distributorCompanyID = databaseApp.Company
                    .Where(c => c.IsDistributor && c.IsActive)
                    .Select(c => (Guid?)c.CompanyID)
                    .FirstOrDefault();
                if (distributorCompanyID == null)
                {
                    distributorCompanyID = databaseApp.Company
                        .Where(c => c.IsCustomer && c.IsActive)
                        .Select(c => (Guid?)c.CompanyID)
                        .FirstOrDefault();
                }
                if (distributorCompanyID == null)
                {
                    distributorCompanyID = databaseApp.InOrder
                        .Select(o => (Guid?)o.DistributorCompanyID)
                        .FirstOrDefault();
                }
                if (distributorCompanyID == null)
                {
                    distributorCompanyID = databaseApp.OutOrder
                        .Select(o => (Guid?)o.CustomerCompanyID)
                        .FirstOrDefault();
                }
                if (distributorCompanyID == null)
                {
                    distributorCompanyID = databaseApp.Company
                        .Select(c => (Guid?)c.CompanyID)
                        .FirstOrDefault();
                }
                if (distributorCompanyID != null)
                    mRPResult.NotDetectedPartnerInOrder.DistributorCompanyID = distributorCompanyID.Value;

                databaseApp.InOrder.Add(mRPResult.NotDetectedPartnerInOrder);
            }

            return mRPResult.NotDetectedPartnerInOrder;
        }


        private (PlanningMRProposal planningMRProposal, InOrderPos inOrderPos) GetPresentInOrderPosPlanning(ConsumptionModel consumptionModel)
        {
            PlanningMRProposal planningMRProposal = null;
            InOrderPos inOrderPos = null;

            var query =
                consumptionModel
                .PlanningMRCons
                .PlanningMRPos_PlanningMRCons
                .Where(c =>
                    c.InOrderPos != null
                    && c.InOrderPos.MaterialID == consumptionModel.PlanningMRCons.MaterialID
                    && c.PlanningMRCons.ConsumptionDate == consumptionModel.PlanningMRCons.ConsumptionDate
                );


            if (query.Any())
            {
                PlanningMRPos planningMRPos = query.FirstOrDefault();
                planningMRProposal = planningMRPos.PlanningMRProposal;
                inOrderPos = planningMRPos.InOrderPos;
            }

            return (planningMRProposal, inOrderPos);
        }

        #endregion

        #region Validation

        public MsgWithDetails Validate(PlanningMR planningMR)
        {
            MsgWithDetails msgWithDetails = new MsgWithDetails();
            switch (planningMR.MRPPlanningPhase)
            {
                case MRPPlanningPhaseEnum.PlanDefinition:
                    msgWithDetails = ValidatePlanDefinition(planningMR);
                    break;
                case MRPPlanningPhaseEnum.MaterialSelection:
                    break;
                case MRPPlanningPhaseEnum.ConsumptionBased:
                    break;
                case MRPPlanningPhaseEnum.RequirementBased:
                    break;
                case MRPPlanningPhaseEnum.FulfillmentProduction:
                    break;
                case MRPPlanningPhaseEnum.FulfillmentInOrder:
                    break;
                case MRPPlanningPhaseEnum.Finished:
                    break;
                default:
                    break;
            }
            return msgWithDetails;
        }

        private MsgWithDetails ValidatePlanDefinition(PlanningMR planningMR)
        {
            MsgWithDetails msgWithDetails = new MsgWithDetails();
            if (planningMR.RangeFrom == null)
            {
                Msg msg = new Msg
                {
                    MessageLevel = eMsgLevel.Error,
                    Message = "RangeFrom don't have value!"
                };
                msgWithDetails.AddDetailMessage(msg);
            }

            if (planningMR.RangeTo == null)
            {
                Msg msg = new Msg
                {
                    MessageLevel = eMsgLevel.Error,
                    Message = "RangeFrom don't have value!"
                };
                msgWithDetails.AddDetailMessage(msg);
            }

            if (planningMR.RangeFrom != null && planningMR.RangeTo != null && planningMR.RangeFrom > planningMR.RangeTo)
            {
                Msg msg = new Msg
                {
                    MessageLevel = eMsgLevel.Error,
                    Message = "RangeFrom must be before RangeTo!"
                };
                msgWithDetails.AddDetailMessage(msg);
            }

            return msgWithDetails;
        }

        public MsgWithDetails DeletePlanningMR(DatabaseApp databaseApp, PlanningMR currentPlanningMR)
        {
            List<PlanningMRProposal> proposals = databaseApp.PlanningMRProposal.Where(c => c.PlanningMRID == currentPlanningMR.PlanningMRID).ToList();
            List<PlanningMRCons> planningMRCons = databaseApp.PlanningMRCons.Where(c => c.PlanningMRID == currentPlanningMR.PlanningMRID).ToList();
            List<PlanningMRPos> planningMRPos = planningMRCons.SelectMany(c => c.PlanningMRPos_PlanningMRCons).ToList();


            foreach (PlanningMRProposal proposal in proposals)
            {
                proposal.DeleteACObject(databaseApp, false);
            }

            foreach (PlanningMRPos plMrPos in planningMRPos)
            {
                plMrPos.DeleteACObject(databaseApp, false);
            }

            foreach (PlanningMRCons consumption in planningMRCons)
            {
                consumption.DeleteACObject(databaseApp, false);
            }

            databaseApp.PlanningMR.Remove(currentPlanningMR);
            return databaseApp.ACSaveChanges();
        }
        #endregion
    }
}
