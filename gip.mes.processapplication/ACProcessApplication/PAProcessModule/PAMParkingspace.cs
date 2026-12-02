// Copyright (c) 2024, gipSoft d.o.o.
// Licensed under the GNU GPLv3 License. See LICENSE file in the project root for full license information.
﻿using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using gip.core.datamodel;
using gip.core.autocomponent;
using gip.core.processapplication;
using gip.mes.datamodel;

namespace gip.mes.processapplication
{
    [ACClassInfo(Const.PackName_VarioAutomation, "en{'Parkingspace'}de{'Stellplatz'}", Global.ACKinds.TPAProcessModule, Global.ACStorableTypes.Required, false, PWGroupVB.PWClassName, true)]
    public class PAMParkingspace : PAProcessModuleVB
    {
        #region c'tors
        public const string SelRuleID_ParkingSpace = "PAMParkingSpace";
        public const string SelRuleID_ParkingSpace_Deselector = "PAMParkingSpace.Deselector";
        public const string SelRuleID_ParkingSpaceSkipModules = "PAMParkingSpace.SkipModules";

        static PAMParkingspace()
        {
            RegisterExecuteHandler(typeof(PAMParkingspace), HandleExecuteACMethod_PAMParkingspace);
            ACRoutingService.RegisterSelectionQuery(SelRuleID_ParkingSpace, (c, p) => c.ComponentInstance is PAMParkingspace, (c, p) => c.ComponentInstance is PAProcessModule);
            ACRoutingService.RegisterSelectionQuery(SelRuleID_ParkingSpace_Deselector, null, (c, p) => c.ComponentInstance is PAMParkingspace);
            ACRoutingService.RegisterSelectionQuery(SelRuleID_ParkingSpaceSkipModules, (c, p) => c.ComponentInstance is PAMParkingspace, null);
        }

        public PAMParkingspace(core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier="")
            : base(acType, content, parentACObject, parameter, acIdentifier)
        {
            _PAPointMatIn1 = new PAPoint(this, nameof(PAPointMatIn1));
            _PAPointMatOut1 = new PAPoint(this, nameof(PAPointMatOut1));
        }

        public override bool ACInit(Global.ACStartTypes startChildMode = Global.ACStartTypes.Automatic)
        {
            if (!base.ACInit(startChildMode))
                return false;

            DatabaseApp appDB = Database as DatabaseApp;
            if (appDB != null)
            {
                gip.mes.datamodel.ACClass thisACClass = ComponentClass.FromAppContext<gip.mes.datamodel.ACClass>(appDB);
                if (thisACClass != null)
                {
                    Facility facility = thisACClass.Facility_VBiFacilityACClass.FirstOrDefault();
                    Facility.ValueT = new ACRef<Facility>(facility, this);
                }
            }

            return true;
        }
        #endregion

        #region Points
        PAPoint _PAPointMatIn1;
        [ACPropertyConnectionPoint(9999, "PointMaterial")]
        public PAPoint PAPointMatIn1
        {
            get
            {
                return _PAPointMatIn1;
            }
        }

        PAPoint _PAPointMatOut1;
        [ACPropertyConnectionPoint(9999, "PointMaterial")]
        [ACPointStateInfo(GlobalProcApp.AvailabilityStatePropName, core.processapplication.AvailabilityState.Idle, GlobalProcApp.AvailabilityStateGroupName, "", Global.Operators.none)]
        public PAPoint PAPointMatOut1
        {
            get
            {
                return _PAPointMatOut1;
            }
        }
        #endregion

        #region Properties
        [ACPropertyBindingSource(401, "Configuration", "en{'Facility'}de{'Lagerplatz'}", "", true, false)]
        public IACContainerTNet<ACRef<Facility>> Facility { get; set; }
        #endregion

        #region Methods
        [ACMethodInfo("", "en{'Refresh Facility'}de{'Aktualisiere Lagerplatz'}", 400, true)]
        public virtual void RefreshFacility(bool preventBroadcast, Guid? fbID)
        {
            int current = RefreshParkingSpace.ValueT;
            current++;
            if (current > 1000)
                current = 0;

            RefreshParkingSpace.ValueT = current;
        }

        [ACPropertyBindingSource]
        public IACContainerTNet<int> RefreshParkingSpace
        {
            get;
            set;
        }
        #endregion

        #region Execute-Helper-Handlers

        protected override bool HandleExecuteACMethod(out object result, AsyncMethodInvocationMode invocationMode, string acMethodName, core.datamodel.ACClassMethod acClassMethod, params object[] acParameter)
        {
            result = null;

            switch (acMethodName)
            {
                case nameof(RefreshFacility):
                    RefreshFacility((bool) acParameter[0], (Guid?)acParameter[1]);
                    return true;
            }

            return base.HandleExecuteACMethod(out result, invocationMode, acMethodName, acClassMethod, acParameter);
        }

        public override IEnumerable<string> GetPropsToObserveForIsEnabled(string acMethodName)
        {
            return base.GetPropsToObserveForIsEnabled(acMethodName);
        }

        public static bool HandleExecuteACMethod_PAMParkingspace(out object result, IACComponent acComponent, string acMethodName, gip.core.datamodel.ACClassMethod acClassMethod, params object[] acParameter)
        {
            return HandleExecuteACMethod_PAProcessModuleVB(out result, acComponent, acMethodName, acClassMethod, acParameter);
        }
        #endregion

    }
}
