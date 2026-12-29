// ***********************************************************************
// Assembly         : gip.bso.facility
// Author           : DLisak
// Created          : 10-16-2012
//
// Last Modified By : DLisak
// Last Modified On : 11-08-2012
// ***********************************************************************
// <copyright file="BSOFacilityCorrection.cs" company="gip mbh, Oftersheim, Germany">
//     Copyright (c) gip mbh, Oftersheim, Germany. All rights reserved.
// </copyright>
// <summary></summary>
// ***********************************************************************
using gip.core.autocomponent;
using gip.core.datamodel;
using gip.mes.autocomponent;
using gip.mes.datamodel;
using gip.mes.facility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace gip.bso.facility
{
    /// <summary>
    /// Class BSOFacilityCorrection
    /// </summary>
    [ACClassInfo(Const.PackName_VarioFacility, "en{'Stock Correction'}de{'Bestandskorrektur'}", Global.ACKinds.TACBSO, Global.ACStorableTypes.NotStorable, true, true, Const.QueryPrefix + FacilityCharge.ClassName)]
    public class BSOFacilityCorrection : BSOFacilityBase
    {
        /// <summary>
        /// The _ booking parameter
        /// </summary>
        ACMethodBooking _BookingParameter;

        #region c´tors

        /// <summary>
        /// Initializes a new instance of the <see cref="BSOFacilityCorrection"/> class.
        /// </summary>
        /// <param name="acType">Type of the ac.</param>
        /// <param name="content">The content.</param>
        /// <param name="parentACObject">The parent AC object.</param>
        /// <param name="parameter">The parameter.</param>
        /// <param name="acIdentifier">The ac identifier.</param>
        public BSOFacilityCorrection(gip.core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
            : base(acType, content, parentACObject, parameter, acIdentifier)
        {
            //DatabaseMode = DatabaseModes.OwnDB;
        }

        /// <summary>
        /// ACs the init.
        /// </summary>
        /// <param name="startChildMode">The start child mode.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise</returns>
        public override bool ACInit(Global.ACStartTypes startChildMode = Global.ACStartTypes.Automatic)
        {
            if (!base.ACInit(startChildMode))
                return false;

            _BookingParameter = ACFacilityManager.ACUrlACTypeSignature("!StockCorrection", gip.core.datamodel.Database.GlobalDatabase) as ACMethodBooking; // Immer Globalen context um Deadlock zu vermeiden 
            return true;
        }

        public override bool ACDeInit(bool deleteACClassTask = false)
        {
            this._BookingParameter = null;
            var b = base.ACDeInit(deleteACClassTask);
            if (_AccessPrimary != null)
            {
                _AccessPrimary.ACDeInit(false);
                _AccessPrimary = null;
            }
            return b;
        }

        #endregion

        #region BSO->ACProperty

        /// <summary>
        /// Gets the current booking parameter.
        /// </summary>
        /// <value>The current booking parameter.</value>
        [ACPropertyCurrent(701, "BookingParameter")]
        public ACMethodBooking CurrentBookingParameter
        {
            get
            {
                return _BookingParameter;
            }
        }

        public override IAccessNav AccessNav { get { return AccessPrimary; } }
        /// <summary>
        /// The _ access primary
        /// </summary>
        ACAccessNav<FacilityCharge> _AccessPrimary;
        /// <summary>
        /// Gets the access primary.
        /// </summary>
        /// <value>The access primary.</value>
        [ACPropertyAccessPrimary(790, FacilityCharge.ClassName)]
        public ACAccessNav<FacilityCharge> AccessPrimary
        {
            get
            {
                if (_AccessPrimary == null && ACType != null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQueryByClass(null, PrimaryNavigationquery(), ACType.ACIdentifier);
                    _AccessPrimary = navACQueryDefinition.NewAccessNav<FacilityCharge>(FacilityCharge.ClassName, this);
                }
                return _AccessPrimary;
            }
        }

        /// <summary>
        /// Gets or sets the selected facility charge.
        /// </summary>
        /// <value>The selected facility charge.</value>
        [ACPropertySelected(702, FacilityCharge.ClassName)]
        public FacilityCharge SelectedFacilityCharge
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
                AccessPrimary.Selected = value;
                OnPropertyChanged("SelectedFacilityCharge");
            }
        }

        /// <summary>
        /// Gets or sets the current facility charge.
        /// </summary>
        /// <value>The current facility charge.</value>
        [ACPropertyCurrent(703, FacilityCharge.ClassName)]
        public FacilityCharge CurrentFacilityCharge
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
                AccessPrimary.Current = value;
            }
        }

        /// <summary>
        /// Gets the facility charge list.
        /// </summary>
        /// <value>The facility charge list.</value>
        [ACPropertyList(704, FacilityCharge.ClassName)]
        public IEnumerable<FacilityCharge> FacilityChargeList
        {
            get
            {
                if (AccessPrimary == null)
                    return null;
                return AccessPrimary.NavList;
            }
        }
        #endregion

        #region BSO->ACMethod
        #region Allgemein
        /// <summary>
        /// Searches this instance.
        /// </summary>
        [ACMethodCommand("BookingParameter", "en{'Search'}de{'Suchen'}", (short)MISort.Search)]
        public void Search()
        {
            if (AccessPrimary == null)
                return;
            AccessPrimary.NavSearch(DatabaseApp);
            OnPropertyChanged("FacilityChargeList");
        }

        /// <summary>
        /// News this instance.
        /// </summary>
        [ACMethodCommand("BookingParameter", Const.New, (short)MISort.New, true)]
        public void New()
        {
            CurrentBookingParameter.ClearBookingData();
            ACState = Const.SMNew;

        }

        /// <summary>
        /// Determines whether [is enabled new].
        /// </summary>
        /// <returns><c>true</c> if [is enabled new]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledNew()
        {
            return true;
        }
        #endregion

        #region Einheit ändern (ChangeStorageUnit)
        /// <summary>
        /// Changes the unit.
        /// </summary>
        [ACMethodCommand("BookingParameter", "en{'Change Unit'}de{'Einheit ändern'}", 701, true)]
        public void ChangeUnit()
        {
            CurrentBookingParameter.BookingType = GlobalApp.FacilityBookingType.ChangeStorageUnit;
            ACFacilityManager.BookFacility(CurrentBookingParameter, this.DatabaseApp);
        }

        /// <summary>
        /// Determines whether [is enabled change unit].
        /// </summary>
        /// <returns><c>true</c> if [is enabled change unit]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledChangeUnit()
        {
            return CurrentBookingParameter.IsEnabled();
        }
        #endregion


        #region Buchung Korrektur (StockCorrectionGeneral, StockCorrectionAdulterated,StockCorrectionStockout,StockCorrectionZeroStockMaterial,StockCorrectionZeroStockFacility  
        /// <summary>
        /// Facilities the stock correction.
        /// </summary>
        [ACMethodCommand("BookingParameter", "en{'Stock Correction'}de{'Bestandskorrektur'}", 702, true)]
        public void FacilityStockCorrection()
        {
            CurrentBookingParameter.BookingType = GlobalApp.FacilityBookingType.StockCorrection;
            ACFacilityManager.BookFacility(CurrentBookingParameter, this.DatabaseApp);
        }
        /// <summary>
        /// Determines whether [is enabled facility stock correction].
        /// </summary>
        /// <returns><c>true</c> if [is enabled facility stock correction]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledFacilityStockCorrection()
        {
            return CurrentBookingParameter.IsEnabled();
        }

        /// <summary>
        /// Materials the zero.
        /// </summary>
        [ACMethodCommand("BookingParameter", "en{'Material Stock = 0'}de{'Materialbestand = 0'}", 703, true)]
        public void MaterialZero()
        {
            CurrentBookingParameter.BookingType = GlobalApp.FacilityBookingType.ZeroStock_Facility_BulkMaterial;
            ACFacilityManager.BookFacility(CurrentBookingParameter, this.DatabaseApp);
        }
        /// <summary>
        /// Determines whether [is enabled material zero].
        /// </summary>
        /// <returns><c>true</c> if [is enabled material zero]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledMaterialZero()
        {
            return CurrentBookingParameter.IsEnabled();
        }

        /// <summary>
        /// Facilities the zero.
        /// </summary>
        [ACMethodCommand("BookingParameter", "en{'Storage Bin Stock = 0'}de{'Lagerplatzbestand = 0'}", 704, true)]
        public void FacilityZero()
        {
            CurrentBookingParameter.BookingType = GlobalApp.FacilityBookingType.ZeroStock_FacilityCharge;
            ACFacilityManager.BookFacility(CurrentBookingParameter, this.DatabaseApp);
        }
        /// <summary>
        /// Determines whether [is enabled facility zero].
        /// </summary>
        /// <returns><c>true</c> if [is enabled facility zero]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledFacilityZero()
        {
            return CurrentBookingParameter.IsEnabled();
        }
        #endregion

        #region Abgleich (MatchingWeightWithQuantityAll, MatchingWeightWithQuantityMaterial, MatchingStockAll,MatchingStockFacility, MatchingStockMaterialAll, MatchingStockMaterialMaterial)
        /// <summary>
        /// Matchings the weight with quantity all.
        /// </summary>
        [ACMethodCommand("BookingParameter", "en{'Completeadjustment Quantity with Weight'}de{'Gesamtabgleich Menge mit Gewicht'}", 705, true)]
        public void MatchingWeightWithQuantityAll()
        {
            CurrentBookingParameter.BookingType = GlobalApp.FacilityBookingType.MatchingFacilityChargeQuantitiesAll;
            ACFacilityManager.BookFacility(CurrentBookingParameter, this.DatabaseApp);
        }

        /// <summary>
        /// Determines whether [is enabled matching weight with quantity all].
        /// </summary>
        /// <returns><c>true</c> if [is enabled matching weight with quantity all]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledMatchingWeightWithQuantityAll()
        {
            return CurrentBookingParameter.IsEnabled();
        }

        /// <summary>
        /// Matchings the weight with quantity material.
        /// </summary>
        [ACMethodCommand("BookingParameter", "en{'Completeadjustment Quantity with Weight Material'}de{'Abgleich Menge mit Gewicht Material'}", 706, true)]
        public void MatchingWeightWithQuantityMaterial()
        {
            CurrentBookingParameter.BookingType = GlobalApp.FacilityBookingType.MatchingFacilityChargeQuantities;
            ACFacilityManager.BookFacility(CurrentBookingParameter, this.DatabaseApp);
        }

        /// <summary>
        /// Determines whether [is enabled matching weight with quantity material].
        /// </summary>
        /// <returns><c>true</c> if [is enabled matching weight with quantity material]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledMatchingWeightWithQuantityMaterial()
        {
            return CurrentBookingParameter.IsEnabled();
        }

        /// <summary>
        /// Matchings the stock all.
        /// </summary>
        [ACMethodCommand("BookingParameter", "en{'Adjustment Stock all Facilitylocation'}de{'Abgleich Bestände für alle Lagerplätze'}", 707, true)]
        public void MatchingStockAll()
        {
            CurrentBookingParameter.BookingType = GlobalApp.FacilityBookingType.MatchingFacilityStockAll;
            ACFacilityManager.BookFacility(CurrentBookingParameter, this.DatabaseApp);
        }

        /// <summary>
        /// Determines whether [is enabled matching stock all].
        /// </summary>
        /// <returns><c>true</c> if [is enabled matching stock all]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledMatchingStockAll()
        {
            return CurrentBookingParameter.IsEnabled();
        }

        /// <summary>
        /// Matchings the stock facility.
        /// </summary>
        [ACMethodCommand("BookingParameter", "en{'Adjustment Stock definite Facilitylocation'}de{'Abgleich Bestände für bestimmten Lagerplatz'}", 708, true)]
        public void MatchingStockFacility()
        {
            CurrentBookingParameter.BookingType = GlobalApp.FacilityBookingType.MatchingFacilityStock;
            ACFacilityManager.BookFacility(CurrentBookingParameter, this.DatabaseApp);
        }

        /// <summary>
        /// Determines whether [is enabled matching stock facility].
        /// </summary>
        /// <returns><c>true</c> if [is enabled matching stock facility]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledMatchingStockFacility()
        {
            return CurrentBookingParameter.IsEnabled();
        }


        /// <summary>
        /// Matchings the material inward facility charge all.
        /// </summary>
        [ACMethodCommand("BookingParameter", "en{'Adjustment Stock all Material'}de{'Abgleich Bestände für alle Material'}", 709, true)]
        public void MatchingMaterialInwardFacilityChargeAll()
        {
            CurrentBookingParameter.BookingType = GlobalApp.FacilityBookingType.MatchingMaterialStockAll;
            ACFacilityManager.BookFacility(CurrentBookingParameter, this.DatabaseApp);
        }

        /// <summary>
        /// Determines whether [is enabled matching material inward facility charge all].
        /// </summary>
        /// <returns><c>true</c> if [is enabled matching material inward facility charge all]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledMatchingMaterialInwardFacilityChargeAll()
        {
            return CurrentBookingParameter.IsEnabled();
        }

        /// <summary>
        /// Matchings the stock material material.
        /// </summary>
        [ACMethodCommand("BookingParameter", "en{'Adjustment Stock definite Material'}de{'Abgleich Bestände für bestimmtes Material'}", 710, true)]
        public void MatchingStockMaterialMaterial()
        {
            CurrentBookingParameter.BookingType = GlobalApp.FacilityBookingType.MatchingMaterialStock;
            ACFacilityManager.BookFacility(CurrentBookingParameter, this.DatabaseApp);
        }

        /// <summary>
        /// Determines whether [is enabled matching stock material material].
        /// </summary>
        /// <returns><c>true</c> if [is enabled matching stock material material]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledMatchingStockMaterialMaterial()
        {
            return CurrentBookingParameter.IsEnabled();
        }

        #endregion

        #region Kostensatz Korrektur (CorrectionCostRateAll, CorrectionCostRateMaterial)
        /// <summary>
        /// Corrections the cost rate all.
        /// </summary>
        [ACMethodCommand("BookingParameter", "en{'Adjustment Costrate'}de{'Korrektur Kostensatz'}", 711, true)]
        public void CorrectionCostRateAll()
        {
            CurrentBookingParameter.BookingType = GlobalApp.FacilityBookingType.CorrectionCostRateAll;
            ACFacilityManager.BookFacility(CurrentBookingParameter, this.DatabaseApp);
        }

        /// <summary>
        /// Determines whether [is enabled correction cost rate all].
        /// </summary>
        /// <returns><c>true</c> if [is enabled correction cost rate all]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledCorrectionCostRateAll()
        {
            return CurrentBookingParameter.IsEnabled();
        }


        /// <summary>
        /// Corrections the cost rate material.
        /// </summary>
        [ACMethodCommand("BookingParameter", "en{'Adjustment Costrate definite Material'}de{'Korrektur Kostensatz für bestimmtes Material'}", 712, true)]
        public void CorrectionCostRateMaterial()
        {
            CurrentBookingParameter.BookingType = GlobalApp.FacilityBookingType.CorrectionCostRateMaterial;
            ACFacilityManager.BookFacility(CurrentBookingParameter, this.DatabaseApp);
        }

        /// <summary>
        /// Determines whether [is enabled correction cost rate material].
        /// </summary>
        /// <returns><c>true</c> if [is enabled correction cost rate material]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledCorrectionCostRateMaterial()
        {
            return CurrentBookingParameter.IsEnabled();
        }
        #endregion


        /// <summary>
        /// News the charge no.
        /// </summary>
        public void NewChargeNo()
        {
            if (!IsEnabledNewChargeNo())
                return;

            FacilityCharge charge = CurrentBookingParameter?.InwardFacilityCharge ?? CurrentFacilityCharge;
            if (charge == null || charge.Material == null)
                return;
            if (charge.EntityState != System.Data.EntityState.Added && !ACSaveChanges())
                return;

            string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(FacilityLot), FacilityLot.NoColumnName, FacilityLot.FormatNewNo, this);
            FacilityLot lot = FacilityLot.NewACObject(DatabaseApp, charge, secondaryKey);
            lot.Material = charge.Material;
            DatabaseApp.FacilityLot.AddObject(lot);
            charge.FacilityLot = lot;
            if (CurrentBookingParameter != null)
                CurrentBookingParameter.InwardFacilityLot = lot;
            OnPropertyChanged(nameof(CurrentFacilityCharge));
            OnPropertyChanged("CurrentBookingParameter");
        }

        /// <summary>
        /// Determines whether [is enabled new charge no].
        /// </summary>
        /// <returns><c>true</c> if [is enabled new charge no]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledNewChargeNo()
        {
            FacilityCharge charge = CurrentBookingParameter?.InwardFacilityCharge ?? CurrentFacilityCharge;
            return charge != null && charge.Material != null;
        }

        /// <summary>
        /// News the split charge no.
        /// </summary>
        public void NewSplitChargeNo()
        {
            if (!IsEnabledNewSplitChargeNo())
                return;

            FacilityCharge charge = CurrentBookingParameter?.OutwardFacilityCharge ?? CurrentBookingParameter?.InwardFacilityCharge ?? CurrentFacilityCharge;
            if (charge == null)
                return;

            int splitNo;
            if (charge.FacilityLotID.HasValue)
                splitNo = (DatabaseApp.FacilityCharge.Where(c => c.FacilityLotID == charge.FacilityLotID).Max(c => (int?)c.SplitNo) ?? 0) + 1;
            else
                splitNo = (DatabaseApp.FacilityCharge.Where(c => c.MaterialID == charge.MaterialID && c.FacilityID == charge.FacilityID && !c.NotAvailable).Max(c => (int?)c.SplitNo) ?? 0) + 1;
            CurrentBookingParameter.InwardSplitNo = splitNo;
            OnPropertyChanged("CurrentBookingParameter");
        }

        /// <summary>
        /// Determines whether [is enabled new split charge no].
        /// </summary>
        /// <returns><c>true</c> if [is enabled new split charge no]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledNewSplitChargeNo()
        {
            return (CurrentBookingParameter?.OutwardFacilityCharge ?? CurrentBookingParameter?.InwardFacilityCharge ?? CurrentFacilityCharge) != null;
        }

        #endregion

        #region Eventhandling
        /// <summary>
        /// ACAction is called when one IACInteractiveObject (Source) wants to inform another IACInteractiveObject (Target) about an relevant interaction-event.
        /// </summary>
        /// <param name="actionArgs">Information about the type of interaction and the source</param>
        public override void ACAction(ACActionArgs actionArgs)
        {
            if (actionArgs.ElementAction == Global.ElementActionType.TabItemActivated)
            {
                OnActivate(actionArgs.DropObject.VBContent);
            }
            else
                base.ACAction(actionArgs);
        }

        /// <summary>
        /// Called when [activate].
        /// </summary>
        /// <param name="page">The page.</param>
        [ACMethodInfo("xxx", "en{'Activate'}de{'Aktiviere'}", 9999, true, Global.ACKinds.MSMethodPrePost)]
        public void OnActivate(string page)
        {
            if (!PreExecute("OnActivate"))
                return;
            PostExecute("OnActivate");

        }
        #endregion

        #region Execute-Helper-Handlers

        protected override bool HandleExecuteACMethod(out object result, AsyncMethodInvocationMode invocationMode, string acMethodName, core.datamodel.ACClassMethod acClassMethod, params object[] acParameter)
        {
            result = null;
            switch (acMethodName)
            {
                case "Search":
                    Search();
                    return true;
                case "New":
                    New();
                    return true;
                case "IsEnabledNew":
                    result = IsEnabledNew();
                    return true;
                case "ChangeUnit":
                    ChangeUnit();
                    return true;
                case "IsEnabledChangeUnit":
                    result = IsEnabledChangeUnit();
                    return true;
                case "FacilityStockCorrection":
                    FacilityStockCorrection();
                    return true;
                case "IsEnabledFacilityStockCorrection":
                    result = IsEnabledFacilityStockCorrection();
                    return true;
                case "MaterialZero":
                    MaterialZero();
                    return true;
                case "IsEnabledMaterialZero":
                    result = IsEnabledMaterialZero();
                    return true;
                case "FacilityZero":
                    FacilityZero();
                    return true;
                case "IsEnabledFacilityZero":
                    result = IsEnabledFacilityZero();
                    return true;
                case "MatchingWeightWithQuantityAll":
                    MatchingWeightWithQuantityAll();
                    return true;
                case "IsEnabledMatchingWeightWithQuantityAll":
                    result = IsEnabledMatchingWeightWithQuantityAll();
                    return true;
                case "MatchingWeightWithQuantityMaterial":
                    MatchingWeightWithQuantityMaterial();
                    return true;
                case "IsEnabledMatchingWeightWithQuantityMaterial":
                    result = IsEnabledMatchingWeightWithQuantityMaterial();
                    return true;
                case "MatchingStockAll":
                    MatchingStockAll();
                    return true;
                case "IsEnabledMatchingStockAll":
                    result = IsEnabledMatchingStockAll();
                    return true;
                case "MatchingStockFacility":
                    MatchingStockFacility();
                    return true;
                case "IsEnabledMatchingStockFacility":
                    result = IsEnabledMatchingStockFacility();
                    return true;
                case "MatchingMaterialInwardFacilityChargeAll":
                    MatchingMaterialInwardFacilityChargeAll();
                    return true;
                case "IsEnabledMatchingMaterialInwardFacilityChargeAll":
                    result = IsEnabledMatchingMaterialInwardFacilityChargeAll();
                    return true;
                case "MatchingStockMaterialMaterial":
                    MatchingStockMaterialMaterial();
                    return true;
                case "IsEnabledMatchingStockMaterialMaterial":
                    result = IsEnabledMatchingStockMaterialMaterial();
                    return true;
                case "CorrectionCostRateAll":
                    CorrectionCostRateAll();
                    return true;
                case "IsEnabledCorrectionCostRateAll":
                    result = IsEnabledCorrectionCostRateAll();
                    return true;
                case "CorrectionCostRateMaterial":
                    CorrectionCostRateMaterial();
                    return true;
                case "IsEnabledCorrectionCostRateMaterial":
                    result = IsEnabledCorrectionCostRateMaterial();
                    return true;
                case "IsEnabledNewChargeNo":
                    result = IsEnabledNewChargeNo();
                    return true;
                case "IsEnabledNewSplitChargeNo":
                    result = IsEnabledNewSplitChargeNo();
                    return true;
                case "OnActivate":
                    OnActivate((String)acParameter[0]);
                    return true;
            }
            return base.HandleExecuteACMethod(out result, invocationMode, acMethodName, acClassMethod, acParameter);
        }

        public override IEnumerable<string> GetPropsToObserveForIsEnabled(string acMethodName)
        {
            switch (acMethodName)
            {
                case nameof(FacilityStockCorrection):
                case nameof(MaterialZero):
                case nameof(FacilityZero):
                    return new[] { "CurrentBookingParameter" };
                case nameof(MatchingWeightWithQuantityAll):
                case nameof(MatchingWeightWithQuantityMaterial):
                case nameof(MatchingStockMaterialMaterial):
                case nameof(CorrectionCostRateAll):
                case nameof(CorrectionCostRateMaterial):
                    return new[] { "CurrentBookingParameter" };
                case nameof(NewChargeNo):
                    return new[] { "CurrentBookingParameter" };
                case nameof(NewSplitChargeNo):
                    return new[] { "CurrentBookingParameter" };
                case nameof(OnActivate):
                    return new[] { "CurrentBookingParameter" };
                default:
                    return base.GetPropsToObserveForIsEnabled(acMethodName);
            }
        }

        #endregion


    }

}
