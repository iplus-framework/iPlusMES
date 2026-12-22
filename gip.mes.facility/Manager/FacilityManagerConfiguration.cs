// Copyright (c) 2024, gipSoft d.o.o.
// Licensed under the GNU GPLv3 License. See LICENSE file in the project root for full license information.
﻿using System;
using System.Linq;
using gip.core.datamodel;
using gip.core.autocomponent;
using gip.mes.datamodel;

namespace gip.mes.facility
{
    public partial class FacilityManager
    {
        protected virtual void CreateConfigParams()
        {
            _DayClosingDays = new ACPropertyConfigValue<int>(this, "DayClosingDays", 0);
            _DayClosingPeriodDayrange = new ACPropertyConfigValue<int>(this, "DayClosingPeriodDayrange", 14);
            _DayClosingLastPeriodDayrange = new ACPropertyConfigValue<int>(this, "DayClosingLastPeriodDayrange", 0);
            _DayClosingLastDayClosing = new ACPropertyConfigValue<DateTime>(this, "DayClosingLastDayClosing", DateTime.MinValue);
            _WeekClosingPeriodWeekrange = new ACPropertyConfigValue<int>(this, "WeekClosingPeriodWeekrange", 5);
            _WeekClosingLastPeriodWeekrange = new ACPropertyConfigValue<int>(this, "WeekClosingLastPeriodWeekrange", 0);
            _WeekClosingLastWeekClosing = new ACPropertyConfigValue<DateTime>(this, "WeekClosingLastWeekClosing", DateTime.MinValue);
            _MonthClosingPeriodMonthrange = new ACPropertyConfigValue<int>(this, "MonthClosingPeriodMonthrange", 12);
            _MonthClosingLastPeriodMonthrange = new ACPropertyConfigValue<int>(this, "MonthClosingLastPeriodMonthrange", 0);
            _MonthClosingLastMonthClosing = new ACPropertyConfigValue<DateTime>(this, "MonthClosingLastMonthClosing", DateTime.MinValue);
            _YearClosingPeriodYearrange = new ACPropertyConfigValue<int>(this, "YearClosingPeriodYearrange", 20);
            _YearClosingLastPeriodYearrange = new ACPropertyConfigValue<int>(this, "YearClosingLastPeriodYearrange", 0);
            _YearClosingLastYearClosing = new ACPropertyConfigValue<DateTime>(this, "YearClosingLastYearClosing", DateTime.MinValue);
            _BookingParameterStackBookingModel = new ACPropertyConfigValue<string>(this, "BookingParameterStackBookingModel", "");
            _GenerateHistoryWhenZero = new ACPropertyConfigValue<bool>(this, "GenerateHistoryWhenZero", false);
            _CreateStockOnMaterialMatching = new ACPropertyConfigValue<bool>(this, "CreateStockOnMaterialMatching", false);
            _CreateStockOnFacilityMatching = new ACPropertyConfigValue<bool>(this, "CreateStockOnFacilityMatching", false);
            _CreateStockOnFacilityLotMatching = new ACPropertyConfigValue<bool>(this, "CreateStockOnFacilityLotMatching", false);
            _CreateStockOnCompanyMaterialMatching = new ACPropertyConfigValue<bool>(this, "CreateStockOnCompanyMaterialMatching", false);
            _CreateStockOnPartslistMatching = new ACPropertyConfigValue<bool>(this, "CreateStockOnPartslistMatching", false);
            _BookingParameterNotAvailableMode = new ACPropertyConfigValue<int>(this, "BookingParameterNotAvailableMode", (int)MDBookingNotAvailableMode.BookingNotAvailableModes.AutoSet);
            _BookingParameterDontAllowNegativeStock = new ACPropertyConfigValue<bool>(this, "BookingParameterDontAllowNegativeStock", false);
            _BookingParameterIgnoreManagement = new ACPropertyConfigValue<bool>(this, "BookingParameterIgnoreManagement", false);
            _BookingParameterQuantityIsAbsolute = new ACPropertyConfigValue<bool>(this, "BookingParameterQuantityIsAbsolute", false);
            _BookingParameterBalancingMode = new ACPropertyConfigValue<int>(this, "BookingParameterBalancingMode", (int)MDBalancingMode.BalancingModes.InwardOn_OutwardOn);
            _RootStoreForVehicles = new ACPropertyConfigValue<string>(this, "RootStoreForVehicles", "");
            _DisplayMaterialOfQuant = new ACPropertyConfigValue<bool>(this, nameof(DisplayMaterialOfQuant), false);
            _FacilityChargeUsageValidation = new ACPropertyConfigValue<FacilityChargeUsageValidationEnum>(this, nameof(FacilityChargeUsageValidation), FacilityChargeUsageValidationEnum.None);
            _FacilityChargeExpirationValidation = new ACPropertyConfigValue<FacilityChargeExpirationValidationEnum>(this, nameof(FacilityChargeExpirationValidation), FacilityChargeExpirationValidationEnum.None);
            _ZeroToleranceCheckMode = new ACPropertyConfigValue<ZeroToleranceCheckModeEnum>(this, nameof(ZeroToleranceCheckMode), ZeroToleranceCheckModeEnum.Direct);
            _ReservationZeroBookingTolerance = new ACPropertyConfigValue<double>(this, "ReservationZeroBookingTolerance", 0.0);
            _FacilityMaterialAcceptanceMode = new ACPropertyConfigValue<FacilityMaterialAcceptanceModeEnum>(this, nameof(FacilityMaterialAcceptanceMode), FacilityMaterialAcceptanceModeEnum.Off);
            _StandardCalculatorClassName = new ACPropertyConfigValue<string>(this, "StandardCalculatorClassName", nameof(StandardCalculator));
            CreateModuleConstants();
        }

        protected virtual void InitConfigParams()
        {
            InitModuleConstants();
            _ = RootStoreForVehicles;
            _ = ReservationZeroBookingTolerance;
            _ = StandardCalculatorClassName;
            _ = FacilityMaterialAcceptanceMode;
        }

        private ACPropertyConfigValue<int> _DayClosingDays;
        [ACPropertyConfig("en{'DayClosingDays'}de{'Tagesabschluss Anzahl Tage'}", DefaultValue = (int)0)]
        public int DayClosingDays
        {
            get
            {
                ResetConfigValuesCache();
                return _DayClosingDays.ValueT;
            }
            set
            {
                _DayClosingDays.ValueT = value;
            }
        }

        private ACPropertyConfigValue<int> _DayClosingPeriodDayrange;
        [ACPropertyConfig("en{'DayClosingPeriodDayrange'}de{'Periodendauer Tagesbereich'}", DefaultValue = (int)14)]
        public int DayClosingPeriodDayrange
        {
            get
            {
                return _DayClosingPeriodDayrange.ValueT;
            }
            set
            {
                _DayClosingPeriodDayrange.ValueT = value;
            }
        }

        private ACPropertyConfigValue<int> _DayClosingLastPeriodDayrange;
        [ACPropertyConfig("en{'DayClosingLastPeriodDayrange'}de{'Letzte Periode Tagesbereich'}", DefaultValue = (int)0)]
        public int DayClosingLastPeriodDayrange
        {
            get
            {
                ResetConfigValuesCache();
                return _DayClosingLastPeriodDayrange.ValueT;
            }
            set
            {
                _DayClosingLastPeriodDayrange.ValueT = value;
            }
        }

        private ACPropertyConfigValue<DateTime> _DayClosingLastDayClosing;
        [ACPropertyConfig("Letzter Tagesabschluss")]
        public DateTime DayClosingLastDayClosing
        {
            get
            {
                ResetConfigValuesCache();
                return _DayClosingLastDayClosing.ValueT;
            }
            set
            {
                _DayClosingLastDayClosing.ValueT = value;
            }
        }


        private ACPropertyConfigValue<int> _WeekClosingPeriodWeekrange;
        [ACPropertyConfig("Periodendauer Wochenbereich", DefaultValue = (int)5)]
        public int WeekClosingPeriodWeekrange
        {
            get
            {
                return _WeekClosingPeriodWeekrange.ValueT;
            }
            set
            {
                _WeekClosingPeriodWeekrange.ValueT = value;
            }
        }

        private ACPropertyConfigValue<int> _WeekClosingLastPeriodWeekrange;
        [ACPropertyConfig("Letzte Periode Wochenbereich", DefaultValue = (int)0)]
        public int WeekClosingLastPeriodWeekrange
        {
            get
            {
                ResetConfigValuesCache();
                return _WeekClosingLastPeriodWeekrange.ValueT;
            }
            set
            {
                _WeekClosingLastPeriodWeekrange.ValueT = value;
            }
        }

        private ACPropertyConfigValue<DateTime> _WeekClosingLastWeekClosing;
        [ACPropertyConfig("Letzter Wochenabschluss")]
        public DateTime WeekClosingLastWeekClosing
        {
            get
            {
                ResetConfigValuesCache();
                return _WeekClosingLastWeekClosing.ValueT;
            }
            set
            {
                _WeekClosingLastWeekClosing.ValueT = value;
            }
        }


        private ACPropertyConfigValue<int> _MonthClosingPeriodMonthrange;
        [ACPropertyConfig("Periodendauer Monatsbereich", DefaultValue = (int)12)]
        public int MonthClosingPeriodMonthrange
        {
            get
            {
                return _MonthClosingPeriodMonthrange.ValueT;
            }
            set
            {
                _MonthClosingPeriodMonthrange.ValueT = value;
            }
        }

        private ACPropertyConfigValue<int> _MonthClosingLastPeriodMonthrange;
        [ACPropertyConfig("Letzte Periode Monatsbereich", DefaultValue = (int)0)]
        public int MonthClosingLastPeriodMonthrange
        {
            get
            {
                ResetConfigValuesCache();
                return _MonthClosingLastPeriodMonthrange.ValueT;
            }
            set
            {
                _MonthClosingLastPeriodMonthrange.ValueT = value;
            }
        }

        private ACPropertyConfigValue<DateTime> _MonthClosingLastMonthClosing;
        [ACPropertyConfig("Letzter Monatsabschluss")]
        public DateTime MonthClosingLastMonthClosing
        {
            get
            {
                ResetConfigValuesCache();
                return _MonthClosingLastMonthClosing.ValueT;
            }
            set
            {
                _MonthClosingLastMonthClosing.ValueT = value;
            }
        }


        private ACPropertyConfigValue<int> _YearClosingPeriodYearrange;
        [ACPropertyConfig("Periodendauer Jahresbereich", DefaultValue = (int)20)]
        public int YearClosingPeriodYearrange
        {
            get
            {
                return _YearClosingPeriodYearrange.ValueT;
            }
            set
            {
                _YearClosingPeriodYearrange.ValueT = value;
            }
        }

        private ACPropertyConfigValue<int> _YearClosingLastPeriodYearrange;
        [ACPropertyConfig("Letzte Periode Jahresbereich", DefaultValue = (int)0)]
        public int YearClosingLastPeriodYearrange
        {
            get
            {
                ResetConfigValuesCache();
                return _YearClosingLastPeriodYearrange.ValueT;
            }
            set
            {
                _YearClosingLastPeriodYearrange.ValueT = value;
            }
        }

        private ACPropertyConfigValue<DateTime> _YearClosingLastYearClosing;
        [ACPropertyConfig("Letzter Jahresabschluss")]
        public DateTime YearClosingLastYearClosing
        {
            get
            {
                ResetConfigValuesCache();
                return _YearClosingLastYearClosing.ValueT;
            }
            set
            {
                _YearClosingLastYearClosing.ValueT = value;
            }
        }

        // BookingParamter Configuration Parameters

        private ACPropertyConfigValue<string> _BookingParameterStackBookingModel;
        [ACPropertyConfig("Standard Schichtenmodell")]
        public string BookingParameterStackBookingModel
        {
            get { return _BookingParameterStackBookingModel.ValueT; }
            set { _BookingParameterStackBookingModel.ValueT = value; }
        }

        private ACPropertyConfigValue<bool> _GenerateHistoryWhenZero;
        [ACPropertyConfig("en{'GenerateHistoryWhenZero'}de{'Erzeuge Bilanzhistorieneintrag bei Nullbestand'}")]
        public virtual bool GenerateHistoryWhenZero
        {
            get
            {
                return _GenerateHistoryWhenZero.ValueT;
            }
            set
            {
                _GenerateHistoryWhenZero.ValueT = value;
            }
        }


        private ACPropertyConfigValue<bool> _CreateStockOnMaterialMatching;
        [ACPropertyConfig("en{'Create Stock-entity on material matching'}de{'Erzeuge Bestandseintrag bei Materialabgleich'}")]
        public virtual bool CreateStockOnMaterialMatching
        {
            get
            {
                return _CreateStockOnMaterialMatching.ValueT;
            }
            set
            {
                _CreateStockOnMaterialMatching.ValueT = value;
            }
        }

        private ACPropertyConfigValue<bool> _CreateStockOnFacilityMatching;
        [ACPropertyConfig("en{'Create Stock-entity on facility matching'}de{'Erzeuge Bestandseintrag bei Lagerplatzabgleich'}")]
        public virtual bool CreateStockOnFacilityMatching
        {
            get
            {
                return _CreateStockOnFacilityMatching.ValueT;
            }
            set
            {
                _CreateStockOnFacilityMatching.ValueT = value;
            }
        }

        private ACPropertyConfigValue<bool> _CreateStockOnFacilityLotMatching;
        [ACPropertyConfig("en{'Create Stock-entity on lot matching'}de{'Erzeuge Bestandseintrag bei Chargenabgleich'}")]
        public virtual bool CreateStockOnFacilityLotMatching
        {
            get
            {
                return _CreateStockOnFacilityLotMatching.ValueT;
            }
            set
            {
                _CreateStockOnFacilityLotMatching.ValueT = value;
            }
        }

        private ACPropertyConfigValue<bool> _CreateStockOnCompanyMaterialMatching;
        [ACPropertyConfig("en{'Create Stock-entity on company material matching'}de{'Erzeuge Bestandseintrag bei Firmenmaterialabgleich'}")]
        public virtual bool CreateStockOnCompanyMaterialMatching
        {
            get
            {
                return _CreateStockOnCompanyMaterialMatching.ValueT;
            }
            set
            {
                _CreateStockOnCompanyMaterialMatching.ValueT = value;
            }
        }

        private ACPropertyConfigValue<bool> _CreateStockOnPartslistMatching;
        [ACPropertyConfig("en{'Create Stock-entity on bill of material matching'}de{'Erzeuge Bestandseintrag bei Stücklistenabgleich'}")]
        public virtual bool CreateStockOnPartslistMatching
        {
            get
            {
                return _CreateStockOnPartslistMatching.ValueT;
            }
            set
            {
                _CreateStockOnPartslistMatching.ValueT = value;
            }
        }

        private ACPropertyConfigValue<int> _BookingParameterNotAvailableMode;
        [ACPropertyConfig("en{'Mode for handling not available state'}de{'Modus zum Umgang mit Nullbestandskennzeichen'}", DefaultValue = (int)MDBookingNotAvailableMode.BookingNotAvailableModes.AutoSet)]
        public int BookingParameterNotAvailableMode
        {
            get { return _BookingParameterNotAvailableMode.ValueT; }
            set { _BookingParameterNotAvailableMode.ValueT = value; }
        }

        private ACPropertyConfigValue<bool> _BookingParameterDontAllowNegativeStock;
        [ACPropertyConfig("en{'No negative Stocks'}de{'Keine negativen Bestände'}", DefaultValue = false)]
        public bool BookingParameterDontAllowNegativeStock
        {
            get { return _BookingParameterDontAllowNegativeStock.ValueT; }
            set { _BookingParameterDontAllowNegativeStock.ValueT = value; }
        }

        private ACPropertyConfigValue<bool> _BookingParameterIgnoreManagement;
        [ACPropertyConfig("en{'Posting if managed from external system'}de{'Buchung auch wenn Lager von ext. System verwaltet'}", DefaultValue = false)]
        public bool BookingParameterIgnoreManagement
        {
            get { return _BookingParameterIgnoreManagement.ValueT; }
            set { _BookingParameterIgnoreManagement.ValueT = value; }
        }

        private ACPropertyConfigValue<bool> _BookingParameterQuantityIsAbsolute;
        [ACPropertyConfig("en{'No differntial postings'}de{'Keine Differenzbuchuchungen'}", DefaultValue = false)]
        public bool BookingParameterQuantityIsAbsolute
        {
            get { return _BookingParameterQuantityIsAbsolute.ValueT; }
            set { _BookingParameterQuantityIsAbsolute.ValueT = value; }
        }

        private ACPropertyConfigValue<int> _BookingParameterBalancingMode;
        [ACPropertyConfig("en{'Balacing on In/Outward fields'}de{'Bilanzierung auf Zu- und Abgangsfeldern'}", DefaultValue = (int)MDBalancingMode.BalancingModes.InwardOn_OutwardOn)]
        public int BookingParameterBalancingMode
        {
            get { return _BookingParameterBalancingMode.ValueT; }
            set { _BookingParameterBalancingMode.ValueT = value; }
        }

        private ACPropertyConfigValue<string> _RootStoreForVehicles;
        [ACPropertyConfig("en{'Store for vehicles'}de{'Lagerort für Fahrzeuge'}")]
        public string RootStoreForVehicles
        {
            get { return _RootStoreForVehicles.ValueT; }
            set { _RootStoreForVehicles.ValueT = value; }
        }

        private ACPropertyConfigValue<bool> _DisplayMaterialOfQuant;
        [ACPropertyConfig(ConstApp.DisplayMaterialOfQuant)]
        public bool DisplayMaterialOfQuant
        {
            get
            {
                return _DisplayMaterialOfQuant.ValueT;
            }
            set
            {
                _DisplayMaterialOfQuant.ValueT = value;
            }
        }

        private ACPropertyConfigValue<FacilityChargeUsageValidationEnum> _FacilityChargeUsageValidation;
        [ACPropertyConfig("en{'Validation for scanned LOT (quant)'}de{'Validierung für gescannte LOT (Quant)'}")]
        public FacilityChargeUsageValidationEnum FacilityChargeUsageValidation
        {
            get
            {
                return _FacilityChargeUsageValidation.ValueT;
            }
            set
            {
                _FacilityChargeUsageValidation.ValueT = value;
            }
        }

        private ACPropertyConfigValue<FacilityChargeExpirationValidationEnum> _FacilityChargeExpirationValidation;
        [ACPropertyConfig("en{'Expiration validation for scanned LOT (quant)'}de{'Verfallsvalidierung für gescannte LOT (Quant)'}")]
        public FacilityChargeExpirationValidationEnum FacilityChargeExpirationValidation
        {
            get
            {
                return _FacilityChargeExpirationValidation.ValueT;
            }
            set
            {
                _FacilityChargeExpirationValidation.ValueT = value;
            }
        }


        private ACPropertyConfigValue<ZeroToleranceCheckModeEnum> _ZeroToleranceCheckMode;
        /// <summary>
        /// 0: direct value comparison; 1: always absolute tolerance comparison; 2: absolute tolerance comparison when silo tolerance <= 0, otherwise direct value comparison
        /// </summary>
        [ACPropertyConfig("en{'Zero Tolerance Check Mode'}de{'Nulltoleranz Prüfmodus'}", DefaultValue = ZeroToleranceCheckModeEnum.Direct)]
        public ZeroToleranceCheckModeEnum ZeroToleranceCheckMode
        {
            get
            {
                return _ZeroToleranceCheckMode.ValueT;
            }
            set
            {
                _ZeroToleranceCheckMode.ValueT = value;
            }
        }


        public Facility GetRootStoreForVehicles(DatabaseApp dbApp)
        {
            string rootStore = RootStoreForVehicles;
            if (String.IsNullOrEmpty(rootStore))
                return null;
            return dbApp.Facility.Where(c => c.FacilityNo == rootStore).FirstOrDefault();
        }

        /// <summary>
        /// Get WF for current facility (Picking)
        /// search into tree hierarchy
        /// </summary>
        /// <param name="facility"></param>
        /// <returns></returns>
        public (gip.core.datamodel.ACClassMethod aCClassMethod, bool wfRunsBatches) GetFacilityWF(Facility facility)
        {
            bool wfRunsBatches = false;
            gip.core.datamodel.ACClassMethod acClassMethod = null;
            Facility currentFacility = facility;
            while (currentFacility != null)
            {
                if (currentFacility.VBiACClassMethodID != null)
                {
                    acClassMethod = currentFacility.ACClassMethod;
                    break;
                }
                currentFacility = currentFacility.Facility1_ParentFacility;
            }

            if (acClassMethod != null)
            {
                Type typePWWF = typeof(PWNodeProcessWorkflow);
                wfRunsBatches = 
                    acClassMethod
                    .ACClassWF_ACClassMethod
                    .ToArray()
                    .Where(c => 
                                c.RefPAACClassMethodID.HasValue && c.PWACClass != null 
                                && c.PWACClass.ObjectType != null 
                                && typePWWF.IsAssignableFrom(c.PWACClass.ObjectType)
                        )
                    .Any();

            }

            return (acClassMethod, wfRunsBatches);
        }

        private ACPropertyConfigValue<FacilityMaterialAcceptanceModeEnum> _FacilityMaterialAcceptanceMode;
        /// <summary>
        /// Controls whether a facility (e.g. silo) accepts a given material based on its FacilityMaterial assignments.
        /// Off: no check (all materials accepted); CheckOnPicking: check on picking;
        /// CheckOnProduction: check on production; CheckAll: check on picking and production.
        /// </summary>
        [ACPropertyConfig("en{'Facility material acceptance mode'}de{'Werksbestandteil Materialannahmemodus'}", DefaultValue = FacilityMaterialAcceptanceModeEnum.Off)]
        public FacilityMaterialAcceptanceModeEnum FacilityMaterialAcceptanceMode
        {
            get { return _FacilityMaterialAcceptanceMode.ValueT; }
            set { _FacilityMaterialAcceptanceMode.ValueT = value; }
        }

        private ACPropertyConfigValue<double> _ReservationZeroBookingTolerance;
        /// <summary>
        /// Tolerance for booking remaining quantity to zero stock when reservation is required and the rest quantity of the reserved quant is below this value
        /// </summary>
        [ACPropertyConfig("en{'Tolerance for booking remaining quantity to zero stock when reservation is required'}de{'Toleranz um Restmenge auf Nullbestand zu buchen wenn Reservierungspflichtig'}", DefaultValue = (double)0.0)]
        public double ReservationZeroBookingTolerance
        {
            get { return _ReservationZeroBookingTolerance.ValueT; }
            set { _ReservationZeroBookingTolerance.ValueT = value; }
        }


        private ACPropertyConfigValue<string> _StandardCalculatorClassName;
        [ACPropertyConfig("en{'Standard calculator class name'}de{'Standardrechner Klassenname'}")]
        public string StandardCalculatorClassName
        {
            get { return _StandardCalculatorClassName.ValueT; }
            set { _StandardCalculatorClassName.ValueT = value; }
        }

        public virtual string GetStandardCalculatorClassName()
        {
            return StandardCalculatorClassName;
        }

    }
}


