// Copyright (c) 2024, gipSoft d.o.o.
// Licensed under the GNU GPLv3 License. See LICENSE file in the project root for full license information.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using gip.core.datamodel;
using gip.core.autocomponent;
using gip.mes.datamodel;
using gip.mes.facility;
using System.Xml;
using gip.core.processapplication;

namespace gip.mes.processapplication
{
    /// <summary>
    /// Class that is responsible for transporting materials from one point to another. 
    /// These may be either raw materials, intermediates or end products. 
    /// The workflow node can also be linked to an intermediate product in a material workflow. 
    /// PWDischarging is used for fully automatic production. 
    /// It calls the PAFDischarging process function asynchronously to delegate the real-time critical tasks to a PLC controller. 
    /// Manufactured, received or relocated quantities are posted via warehouse management (ACFacilityMan ager). 
    /// It can work with different data contexts (production and picking orders or delivery notes).
    /// </summary>
    /// <seealso cref="gip.core.autocomponent.PWNodeProcessMethod" />
    /// <seealso cref="gip.core.autocomponent.IPWNodeDeliverMaterial" />
    /// <seealso cref="gip.core.autocomponent.IACMyConfigCache" />
    [ACClassInfo(Const.PackName_VarioAutomation, "en{'Workflow class discharging'}de{'Workflowklasse zum Entleeren'}", Global.ACKinds.TPWNodeMethod, Global.ACStorableTypes.Optional, false, PWMethodVBBase.PWClassName, true)]
    public partial class PWDischarging : PWNodeProcessMethod, IPWNodeDeliverMaterial
    {
        public const string PWClassName = "PWDischarging";

        #region c´tors
        static PWDischarging()
        {
            ACMethod method;
            method = new ACMethod(ACStateConst.SMStarting);
            Dictionary<string, string> paramTranslation = new Dictionary<string, string>();
            method.ParameterValueList.Add(new ACValue("SkipIfNoComp", typeof(bool), false, Global.ParamOption.Required));
            paramTranslation.Add("SkipIfNoComp", "en{'Skip if no components dosed'}de{'Überspringe wenn keine Komponente dosiert'}");
            method.ParameterValueList.Add(new ACValue("LimitToMaxCapOfDest", typeof(bool), false, Global.ParamOption.Optional));
            paramTranslation.Add("LimitToMaxCapOfDest", "en{'Limit filling of destination to available space'}de{'Limitiere Zielbefüllung auf rechnerischen Restinhalt'}");
            method.ParameterValueList.Add(new ACValue("PrePostQOnDest", typeof(double), 0.0, Global.ParamOption.Optional));
            paramTranslation.Add("PrePostQOnDest", "en{'Pre posting quantity to destination at start'}de{'Vorbuchungsmenge auf Ziel bei Start'}");
            method.ParameterValueList.Add(new ACValue("NoPostingOnRelocation", typeof(bool), false, Global.ParamOption.Optional));
            paramTranslation.Add("NoPostingOnRelocation", "en{'No posting at relocation'}de{'Keine Buchung bei Umlagerung'}");
            method.ParameterValueList.Add(new ACValue("KeepPlannedDestOnEmptying", typeof(bool), false, Global.ParamOption.Optional));
            paramTranslation.Add("KeepPlannedDestOnEmptying", "en{'Keep planned destination on emptying mode'}de{'Geplantes Ziel im Entleerungsmodus beibehalten'}");
            method.ParameterValueList.Add(new ACValue("SkipPredCount", typeof(short), 0, Global.ParamOption.Optional));
            paramTranslation.Add("SkipPredCount", "en{'Search limit predecessors (- outside of group)'}de{'Begrenzung Vorgängersuche (- ausserhalb von Gruppe)'}");
            method.ParameterValueList.Add(new ACValue("PostingBehaviour", typeof(PostingBehaviourEnum), PostingBehaviourEnum.NotSet, Global.ParamOption.Optional));
            paramTranslation.Add("PostingBehaviour", "en{'Posting behaviour'}de{'Buchungsverhalten'}");
            method.ParameterValueList.Add(new ACValue("IgnorePredecessors", typeof(string), null, Global.ParamOption.Optional));
            paramTranslation.Add("IgnorePredecessors", "en{'Ignore predecessor groups'}de{'Ignoriere Vorgangsgruppen'}");
            method.ParameterValueList.Add(new ACValue("LossCorrectionFactor", typeof(double?), null, Global.ParamOption.Optional));
            paramTranslation.Add("LossCorrectionFactor", "en{'Loss correction factor 0 = bill of material factor, n=%'}de{'Verlustfaktor 0 = Rezept Faktor, n=%'}");
            method.ParameterValueList.Add(new ACValue("ClassCode", typeof(short), 0, Global.ParamOption.Optional));
            paramTranslation.Add("ClassCode", "en{'Classification allowed destinations'}de{'Klassifizierung erlaubte Ziele'}");
            method.ParameterValueList.Add(new ACValue("SWTOn", typeof(bool), false, Global.ParamOption.Optional));
            paramTranslation.Add("SWTOn", "en{'SWT On'}de{'SWT An'}");
            method.ParameterValueList.Add(new ACValue("KeepSameRoute", typeof(bool), false, Global.ParamOption.Optional));
            paramTranslation.Add("KeepSameRoute", "en{'Keep same Route'}de{'Gleiche Route beibehalten'}");
            method.ParameterValueList.Add(new ACValue(nameof(InwardAutoSplitQuant), typeof(int), 0, Global.ParamOption.Optional));
            paramTranslation.Add(nameof(InwardAutoSplitQuant), "en{'Auto split quant on inward posting increment num.'}de{'Splitte quant bei Zugangsbuchung mit fortlaufender Nummer'}");

            var wrapper = new ACMethodWrapper(method, "en{'Configuration'}de{'Konfiguration'}", typeof(PWDischarging), paramTranslation, null);
            ACMethod.RegisterVirtualMethod(typeof(PWDischarging), ACStateConst.SMStarting, wrapper);
            RegisterExecuteHandler(typeof(PWDischarging), HandleExecuteACMethod_PWDischarging);
        }

        public PWDischarging(core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier="")
            : base(acType, content, parentACObject, parameter, acIdentifier)
        {
        }

        public override bool ACInit(Global.ACStartTypes startChildMode = Global.ACStartTypes.Automatic)
        {
            if (!base.ACInit(startChildMode))
                return false;
            return true;
        }

        public override async Task<bool> ACDeInit(bool deleteACClassTask = false)
        {
            using (ACMonitor.Lock(_20015_LockValue))
            {
                _CacheModuleDestinations = null;
                _LastTargets = null;
                _NoTargetWait = null;
                _NoTargetLongWait = null;
                _CheckIfAutomaticTargetChangePossible = null;
                _IsWaitingOnTarget = false;
                _CurrentDischargingRoute = null;
                _CriticalRouteFoundAcknowledged = 0;
            }

            CurrentDisEntityID.ValueT = Guid.Empty;

            return await base.ACDeInit(deleteACClassTask);
        }

        public override void Recycle(IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
        {
            using (ACMonitor.Lock(_20015_LockValue))
            {
                _CacheModuleDestinations = null;
                _LastTargets = null;
                _NoTargetWait = null;
                _NoTargetLongWait = null;
                _CheckIfAutomaticTargetChangePossible = null;
                _IsWaitingOnTarget = false;
                _CurrentDischargingRoute = null;
                _CriticalRouteFoundAcknowledged = 0;
            }

            CurrentDisEntityID.ValueT = Guid.Empty;

            base.Recycle(content, parentACObject, parameter, acIdentifier);
        }
        #endregion

        #region Enums and Const

        public enum StartDisResult
        {
            WaitForCallback = 0,
            CycleWait = 1,
            FastCycleWait = 2,
            CancelDischarging = 3
        }

        #endregion

        #region Properties
        public T ParentPWMethod<T>() where T : PWMethodVBBase
        {
            if (ParentRootWFNode == null)
                return null;
            return ParentRootWFNode as T;
        }

        public bool IsProduction
        {
            get
            {
                return ParentPWMethod<PWMethodProduction>() != null;
            }
        }

        public bool IsIntake
        {
            get
            {
                return ParentPWMethod<PWMethodIntake>() != null;
            }
        }

        public bool IsLoading
        {
            get
            {
                return ParentPWMethod<PWMethodLoading>() != null;
            }
        }

        public bool IsRelocation
        {
            get
            {
                return ParentPWMethod<PWMethodRelocation>() != null;
            }
        }

        public bool IsTransport
        {
            get
            {
                return ParentPWMethod<PWMethodTransportBase>() != null;
            }
        }

        public virtual bool IsLastDischargingNode
        {
            get
            {
                return false;
            }
        }


        protected FacilityManager ACFacilityManager
        {
            get
            {
                PWMethodVBBase pwMethodTransport = ParentPWMethod<PWMethodVBBase>();
                return pwMethodTransport != null ? pwMethodTransport.ACFacilityManager : null;
            }
        }

        /// <summary>
        /// Called when the discharging node assigns a material to an empty destination silo at start,
        /// because the actual facility posting is created only when discharging completes.
        /// </summary>
        protected virtual void OnDestinationFacilityMaterialAssigned(DatabaseApp dbApp, Facility sourceFacility, Facility destinationFacility)
        {
            ACFacilityManager?.OnDischargingFacilityMaterialAssigned(dbApp, sourceFacility, destinationFacility);
        }


        public PAFDischarging CurrentExecutingFunction
        {
            get
            {
                return GetCurrentExecutingFunction<PAFDischarging>();
            }
        }

        private Route _CurrentDischargingRoute;
        [ACPropertyInfo(true, 9999, "", "", "", false)]
        public Route CurrentDischargingRoute
        {
            get
            {

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    return _CurrentDischargingRoute;
                }
            }
            set
            {

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    _CurrentDischargingRoute = value;
                }
                OnPropertyChanged("CurrentDischargingRoute");
            }
        }

        private DateTime? _NoTargetWait;
        protected DateTime? NoTargetWait
        {
            get
            {

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    return _NoTargetWait;
                }
            }
            set
            {

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    _NoTargetWait = value;
                }
            }
        }


        private bool? _CheckIfAutomaticTargetChangePossible = null;
        protected bool? CheckIfAutomaticTargetChangePossible
        {
            get
            {

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    return _CheckIfAutomaticTargetChangePossible;
                }
            }
            set
            {

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    _CheckIfAutomaticTargetChangePossible = value;
                }
            }
        }

        private bool _IsWaitingOnTarget;
        public bool IsWaitingOnTarget
        {
            get
            {
                bool isWaitingOnTarget;

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    isWaitingOnTarget = _IsWaitingOnTarget;
                }

                return (NoTargetWait.HasValue || isWaitingOnTarget) && IsSubscribedToWorkCycle;
            }
            protected set
            {

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    _IsWaitingOnTarget = value;
                }
            }
        }

        /// <summary>
        /// If Discharging is to a Processmodule, then the Routing-Results for possible destination-modules is cached here.
        /// _LastTargets is null
        /// </summary>
        private Guid[] _CacheModuleDestinations = null;
        protected Guid[] CacheModuleDestinations
        {
            get
            {

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    if (_CacheModuleDestinations == null)
                        return null;
                    return _CacheModuleDestinations.ToArray();
                }
            }
            set
            {

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    _CacheModuleDestinations = value;
                }
            }
        }

        /// <summary>
        /// If Discharging is to a Facility/Silo, then the last determined Targets are cached here
        /// _CacheModuleDestinations is null
        /// </summary>
        private Guid[] _LastTargets = null;
        protected Guid[] LastTargets
        {
            get
            {

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    if (_LastTargets == null)
                        return null;
                    return _LastTargets.ToArray();
                }
            }
            set
            {

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    _LastTargets = value;
                }
            }
        }


        private DateTime? _NoTargetLongWait;
        protected DateTime? NoTargetLongWait
        {
            get
            {

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    return _NoTargetLongWait;
                }
            }
            set
            {

                using (ACMonitor.Lock(_20015_LockValue))
                {
                    _NoTargetLongWait = value;
                }
            }
        }

        protected short _CriticalRouteFoundAcknowledged = 0;


        protected bool SkipIfNoComp
        {
            get
            {
                var method = MyConfiguration;
                if (method != null)
                {
                    var acValue = method.ParameterValueList.GetACValue("SkipIfNoComp");
                    if (acValue != null)
                    {
                        return acValue.ParamAsBoolean;
                    }
                }
                return false;
            }
        }


        protected short SkipPredCount
        {
            get
            {
                var method = MyConfiguration;
                if (method != null)
                {
                    var acValue = method.ParameterValueList.GetACValue("SkipPredCount");
                    if (acValue != null)
                    {
                        return acValue.ParamAsInt16;
                    }
                }
                return 0;
            }
        }

        protected string IgnorePredecessors
        {
            get
            {
                var method = MyConfiguration;
                if (method != null)
                {
                    var acValue = method.ParameterValueList.GetACValue("IgnorePredecessors");
                    if (acValue != null)
                    {
                        return acValue.ParamAsString;
                    }
                }
                return null;
            }
        }

        protected bool LimitToMaxCapOfDest
        {
            get
            {
                var method = MyConfiguration;
                if (method != null)
                {
                    var acValue = method.ParameterValueList.GetACValue("LimitToMaxCapOfDest");
                    if (acValue != null)
                    {
                        return acValue.ParamAsBoolean;
                    }
                }
                return false;
            }
        }

        protected bool KeepPlannedDestOnEmptying
        {
            get
            {
                var method = MyConfiguration;
                if (method != null)
                {
                    var acValue = method.ParameterValueList.GetACValue("KeepPlannedDestOnEmptying");
                    if (acValue != null)
                    {
                        return acValue.ParamAsBoolean;
                    }
                }
                return false;
            }
        }

        protected double PrePostQOnDest
        {
            get
            {
                var method = MyConfiguration;
                if (method != null)
                {
                    var acValue = method.ParameterValueList.GetACValue("PrePostQOnDest");
                    if (acValue != null)
                    {
                        return acValue.ParamAsDouble;
                    }
                }
                return 0.0;
            }
        }

        protected bool NoPostingOnRelocation
        {
            get
            {
                var method = MyConfiguration;
                if (method != null)
                {
                    var acValue = method.ParameterValueList.GetACValue("NoPostingOnRelocation");
                    if (acValue != null)
                    {
                        return acValue.ParamAsBoolean;
                    }
                }
                return false;
            }
        }

        public PostingBehaviourEnum PostingBehaviour
        {
            get
            {
                var method = MyConfiguration;
                if (method != null)
                {
                    var acValue = method.ParameterValueList.GetACValue("PostingBehaviour");
                    if (acValue != null)
                    {
                        return (PostingBehaviourEnum)acValue.ParamAsInt16;
                    }
                }
                return PostingBehaviourEnum.NotSet;
            }
        }

        [ACPropertyBindingSource(9999, "", "", "", false, true)]
        public IACContainerTNet<Guid> CurrentDisEntityID { get; set; }

        public override bool IsSkippable
        {
            get
            {
                return false;
            }
        }

        protected double? LossCorrectionFactor
        {
            get
            {
                var method = MyConfiguration;
                if (method != null)
                {
                    var acValue = method.ParameterValueList.GetACValue("LossCorrectionFactor");
                    if (acValue != null && acValue.Value != null)
                    {
                        return acValue.ParamAsDouble;
                    }
                }
                return null;
            }
        }

        public bool SWTOn
        {
            get
            {
                var method = MyConfiguration;
                if (method != null)
                {
                    var acValue = method.ParameterValueList.GetACValue("SWTOn");
                    if (acValue != null)
                    {
                        return acValue.ParamAsBoolean;
                    }
                }
                return false;
            }
        }

        public bool IsAutomaticContinousWeighing
        {
            get
            {
                PAEScaleTotalizing scale = TotalizingScaleIfSWT;
                if (scale == null)
                    return false;
                return scale.SWTTipWeight >= 0.0001;
            }
        }

        private PAEScaleTotalizing TotalizingScaleIfSWT
        {
            get
            {
                if (!SWTOn)
                    return null;
                IPAMContScale pamScale = this.ParentPWGroup.AccessedProcessModule as IPAMContScale;
                if (pamScale == null)
                    return null;
                return pamScale.Scale as PAEScaleTotalizing;
            }
        }

        public bool KeepSameRoute
        {
            get
            {
                var method = MyConfiguration;
                if (method != null)
                {
                    var acValue = method.ParameterValueList.GetACValue("KeepSameRoute");
                    if (acValue != null)
                    {
                        return acValue.ParamAsBoolean;
                    }
                }
                return false;
            }
        }

        public int InwardAutoSplitQuant
        {
            get
            {
                var method = MyConfiguration;
                if (method != null)
                {
                    var acValue = method.ParameterValueList.GetACValue(nameof(InwardAutoSplitQuant));
                    if (acValue != null)
                        return (int)acValue.Value;
                }
                return 0;
            }
        }

        #endregion

        #region Methods

        #region Execute-Helper-Handlers
        protected override bool HandleExecuteACMethod(out object result, AsyncMethodInvocationMode invocationMode, string acMethodName, gip.core.datamodel.ACClassMethod acClassMethod, params object[] acParameter)
        {
            result = null;
            switch (acMethodName)
            {
                case nameof(EnterExtraDisTargetDest):
                    EnterExtraDisTargetDest();
                    return true;
                case nameof(IsEnabledEnterExtraDisTargetDest):
                    result = IsEnabledEnterExtraDisTargetDest();
                    return true;
                case nameof(CriticalRouteAck):
                    CriticalRouteAck();
                    return true;
                case nameof(IsEnabledCriticalRouteAck):
                    result = IsEnabledCriticalRouteAck();
                    return true;
            }
            return base.HandleExecuteACMethod(out result, invocationMode, acMethodName, acClassMethod, acParameter);
        }

        public override IEnumerable<string> GetPropsToObserveForIsEnabled(string acMethodName)
        {
            switch (acMethodName)
            {
                case nameof(EnterExtraDisTargetDest):
                case nameof(IsEnabledEnterExtraDisTargetDest):
                    return new string[] { nameof(ProcessAlarm) };
                case nameof(CriticalRouteAck):
                case nameof(IsEnabledCriticalRouteAck):
                    return new string[] { nameof(InitState) };
            }
            return base.GetPropsToObserveForIsEnabled(acMethodName);
        }

        public static bool HandleExecuteACMethod_PWDischarging(out object result, IACComponent acComponent, string acMethodName, gip.core.datamodel.ACClassMethod acClassMethod, params object[] acParameter)
        {
            return HandleExecuteACMethod_PWNodeProcessMethod(out result, acComponent, acMethodName, acClassMethod, acParameter);
        }
#endregion


#region ACState

        public override void SMIdle()
        {
            CacheModuleDestinations = null;
            LastTargets = null;
            _CriticalRouteFoundAcknowledged = 0;
            base.SMIdle();
        }

        public override void Start()
        {
            if (IsEnabledStartInternal())
                CurrentACState = ACStateEnum.SMStarting;
            else if (CurrentACState == ACStateEnum.SMBreakPoint)
                CurrentACState = ACStateEnum.SMBreakPointStart;
            else if (CurrentACState == ACStateEnum.SMRunning)
            {
                gip.core.processapplication.PAEScaleTotalizing totalizingScale = TotalizingScaleIfSWT;
                if (IsAutomaticContinousWeighing && totalizingScale != null)
                {
                    PAFDischarging discharging = CurrentExecutingFunction;
                    if (discharging != null && discharging.CurrentACState > ACStateEnum.SMStarting && discharging.CurrentACState < ACStateEnum.SMCompleted)
                    {
                        List<IPWNodeReceiveMaterial> previousDosings = PWDosing.FindPreviousDosingsInPWGroup<IPWNodeReceiveMaterial>(this);
                        if (previousDosings != null && previousDosings.Any())
                        {
                            bool allDosingsIdle = true;
                            foreach (PWDosing pwDosing in previousDosings)
                            {
                                if (pwDosing.CurrentACState >= ACStateEnum.SMStarting)
                                {
                                    allDosingsIdle = false;
                                    break;
                                }
                            }
                            if (allDosingsIdle)
                            {
                                discharging.Stopp();
                            }
                        }
                    }
                }
            }
        }

        [ACMethodState("en{'Executing'}de{'Ausführend'}", 20, true)]
        public override void SMStarting()
        {
            var pwGroup = ParentPWGroup;
            if (!CheckParentGroupAndHandleSkipMode())
                return;

            if (   ((ACSubStateEnum)pwGroup.CurrentACSubState).HasFlag(ACSubStateEnum.SMBatchCancelled)
                || ((ACSubStateEnum)RootPW.CurrentACSubState).HasFlag(ACSubStateEnum.SMBatchCancelled))
            {
                // Falls durch tiefere Callstacks der Status schon weitergeschaltet worden ist, dann schalte Status nicht weiter
                if (CurrentACState == ACStateEnum.SMStarting)
                    CurrentACState = ACStateEnum.SMCompleted;
                return;
            }
            if (SkipIfNoComp)
            {
                bool hasRunSomeDosings = false;
                List<IPWNodeReceiveMaterial> previousDosings = PWDosing.FindPreviousDosingsInPWGroup<IPWNodeReceiveMaterial>(this, SkipPredCount == 0 ? 40 : Math.Abs(SkipPredCount), SkipPredCount >= 0, IgnorePredecessors);
                if (previousDosings != null)
                    hasRunSomeDosings = previousDosings.Where(c => c.HasRunSomeDosings).Any();
                if (!hasRunSomeDosings)
                {
                    if (CurrentACState == ACStateEnum.SMStarting)
                        CurrentACState = ACStateEnum.SMCompleted;
                    return;
                }
            }

            core.datamodel.ACClassMethod refPAACClassMethod = RefACClassMethodOfContentWF;
            if (refPAACClassMethod != null)
            {
                PAProcessModule module = null;
                if (ParentPWGroup.NeedsAProcessModule && (ACOperationMode == ACOperationModes.Live || ACOperationMode == ACOperationModes.Simulation))
                    module = ParentPWGroup.AccessedProcessModule;
                // Testmode
                else
                    module = ParentPWGroup.ProcessModuleForTestmode;

                if (module == null)
                {
                    // TODO: Meldung: Programmfehler, darf nicht vorkommen
                    return;
                }

                if (NoTargetWait.HasValue && DateTime.Now < NoTargetWait.Value) // Zyklisches Warten um zyklische Datenbankabfragen zu minimieren
                    return;
                NoTargetWait = null;
                _CriticalRouteFoundAcknowledged = 0;
                CheckIfAutomaticTargetChangePossible = null;
                StartDisResult result = StartDischarging(module);
                if (result == StartDisResult.CycleWait || result == StartDisResult.FastCycleWait)
                {
                    if (result == StartDisResult.CycleWait)
                        NoTargetWait = DateTime.Now + TimeSpan.FromSeconds(10);
                    IsWaitingOnTarget = true;
                    SubscribeToProjectWorkCycle();
                    return;
                }
                else if (result == StartDisResult.WaitForCallback)
                {
                    IsWaitingOnTarget = false;
                    NoTargetWait = null;
                    // Falls durch tiefere Callstacks der Status schon weitergeschaltet worden ist, dann schalte Status nicht weiter
                    if (CurrentACState == ACStateEnum.SMStarting)
                        CurrentACState = ACStateEnum.SMRunning;
                    return;
                }
                else
                {
                    IsWaitingOnTarget = false;
                    NoTargetWait = null;
                    // Falls durch tiefere Callstacks der Status schon weitergeschaltet worden ist, dann schalte Status nicht weiter
                    if (CurrentACState == ACStateEnum.SMStarting)
                        CurrentACState = ACStateEnum.SMCompleted;
                    return;
                }
            }

            // Falls module.AddTask synchron ausgeführt wurde, dann ist der Status schon weiter
            if (CurrentACState == ACStateEnum.SMStarting)
            {
                CurrentACState = ACStateEnum.SMRunning;
                //PostExecute(PABaseState.SMStarting);
            }
        }

        public override void SMRunning()
        {
            if (NoTargetWait.HasValue && DateTime.Now < NoTargetWait.Value) // Zyklisches Warten um zyklische Datenbankabfragen zu minimieren
                return;

            // TODO: Check Vollmelder => Automatischer Zielwschsel
            PAFDischarging discharging = CurrentExecutingFunction;

            // Falls Dosierung zur Zeit aktiv ist, dann gibt es auch einen Eintrag in der TaskSubscriptionListe
            if (discharging != null)
            {
                SubscribeToProjectWorkCycle();
                if (discharging.CurrentACState != ACStateEnum.SMIdle)
                {
                    StartDisResult result = OnHandleStateCheckFullSilo(discharging);
                    if (result == StartDisResult.CycleWait)
                    {
                        NoTargetWait = DateTime.Now + TimeSpan.FromSeconds(10);
                        return;
                    }
                }
            }
            NoTargetWait = null;
            IsWaitingOnTarget = false;
        }

        public virtual StartDisResult StartDischarging(PAProcessModule module)
        {
            // TODO Handle Methods for In- / Out- and Relocation-Methods
            if (!IsProduction && !IsIntake && !IsRelocation && !IsLoading)
                return StartDisResult.CancelDischarging;

            // Falls Produktionsauftrag
            if (IsProduction)
            {
                return StartDischargingProd(module);
            }
            else if (IsIntake)
            {
                return StartDischargingIntake(module);
            }
            else if (IsRelocation)
            {
                return StartDischargingRelocation(module);
            }
            else if (IsLoading)
            {
                return StartDischargingLoading(module);
            }
            return StartDisResult.CancelDischarging;
        }

        /// <summary>
        /// 2.1 Zyklische Aufrufmethode bei Zielvollmeldung
        /// </summary>
        public virtual StartDisResult OnHandleStateCheckFullSilo(PAFDischarging discharging)
        {
            // TODO: Handle Methods Out- and Relocation-Methods
            if (!IsProduction && !IsIntake && !IsRelocation && !IsLoading)
                return StartDisResult.WaitForCallback;

            //if (!IsConditionForDestinationChange(discharging))
            //{
            //    NoTargetWait = null;
            //    return StartDisResult.WaitForCallback;
            //}
            //else if (!discharging.FaultAckDestinationFull.ValueT && CheckIfAutomaticTargetChangePossible.HasValue)
            //{
            //    return StartDisResult.CycleWait;
            //}
            //else if (discharging.FaultAckDestinationFull.ValueT && CheckIfAutomaticTargetChangePossible.HasValue)
            //{
            //    CheckIfAutomaticTargetChangePossible = null;
            //    discharging.FaultAckDestinationFull.ValueT = false;
            //}

            if (!IsConditionForDestinationChange(discharging))
            {
                if (discharging.StateDestinationFull.ValueT == PANotifyState.Off && CheckIfAutomaticTargetChangePossible.HasValue)
                    CheckIfAutomaticTargetChangePossible = null;
                NoTargetWait = null;
                return StartDisResult.WaitForCallback;
            }
            // If Target full, but last destination-search was unsucessfull, then wait for User-Acknowledge
            if (   discharging.StateDestinationFull.ValueT != PANotifyState.Off
                && !discharging.FaultAckDestinationFull.ValueT
                && CheckIfAutomaticTargetChangePossible.HasValue
                && !CheckIfAutomaticTargetChangePossible.Value)
            {
                return StartDisResult.CycleWait;
            }
            // Destination Changed and wait for Response from PLC -> Wait
            if (discharging.StateDestinationFull.ValueT != PANotifyState.Off
                && discharging.FaultAckDestinationFull.ValueT
                && CheckIfAutomaticTargetChangePossible.HasValue
                && CheckIfAutomaticTargetChangePossible.Value)
            {
                return StartDisResult.CycleWait;
            }
            if (   discharging.StateDestinationFull.ValueT != PANotifyState.Off
                && discharging.FaultAckDestinationFull.ValueT
                && CheckIfAutomaticTargetChangePossible.HasValue
                && IsSimulationOn)
            {
                CheckIfAutomaticTargetChangePossible = null;
                discharging.FaultAckDestinationFull.ValueT = false;
            }

            // Wenn Ziel-Voll-Meldung kommt aber der Schritt breits im Leerfahren ist dann keinen Zielwechsel mehr durchführen
            if (!CanChangeDestOnStopping && discharging.CurrentACState == ACStateEnum.SMStopping)
            {
                discharging.AcknowledgeAlarms();
                return StartDisResult.WaitForCallback;
            }

            // If tragetSilo is null, then dicharging is to Processmodule and not to Silo
            PAProcessModule targetModule = TargetPAModule(null);
            if (targetModule == null)
            {
                return StartDisResult.WaitForCallback;
            }

            // Falls Produktionsauftrag
            if (IsProduction)
            {
                return OnHandleStateCheckFullSiloProd(discharging, targetModule);
            }
            else if (IsIntake && ParentPWGroup != null)
            {
                return OnHandleStateCheckFullSiloIntake(discharging, targetModule, ParentPWGroup.AccessedProcessModule);
            }
            else if (IsRelocation && ParentPWGroup != null)
            {
                return OnHandleStateCheckFullSiloRelocation(discharging, targetModule, ParentPWGroup.AccessedProcessModule);
            }
            else if (IsLoading && ParentPWGroup != null)
            {
                return OnHandleStateCheckFullSiloLoading(discharging, targetModule, ParentPWGroup.AccessedProcessModule);
            }
            return StartDisResult.WaitForCallback;
        }

        public virtual bool IsConditionForDestinationChange(PAFDischarging discharging)
        {
            return discharging.StateDestinationFull.ValueT != PANotifyState.Off;
        }

        protected virtual bool CanChangeDestOnStopping
        {
            get
            {
                return false;
            }
        }

        public override void SMCompleted()
        {
            if (ParentPWGroup != null)
            {
                IPAMCont cont = ParentPWGroup.AccessedProcessModule as IPAMCont;
                if (cont != null)
                    cont.ResetFillVolume();
            }

            base.SMCompleted();
        }

        #endregion


        #region Callback
        public override void TaskCallback(IACPointNetBase sender, ACEventArgs e, IACObject wrapObject)
        {
            _InCallback = true;
            try
            {
                if (e != null)
                {
                    IACTask taskEntry = wrapObject as IACTask;
                    ACMethodEventArgs eM = e as ACMethodEventArgs;
                    _CurrentMethodEventArgs = eM;
                    if (taskEntry.State == PointProcessingState.Deleted && CurrentACState != ACStateEnum.SMIdle)
                    {
                        CheckIfAutomaticTargetChangePossible = null;
                        ACMethod acMethod = e.ParentACMethod;
                        if (acMethod == null)
                            acMethod = taskEntry.ACMethod;
                        if (ParentPWGroup == null)
                        {
                            Messages.LogError(this.GetACUrl(), "TaskCallback()", "ParentPWGroup is null");
                            return;
                        }
                        PAProcessFunction discharging = ParentPWGroup.GetExecutingFunction<PAProcessFunction>(taskEntry.RequestID);
                        CheckIfAutomaticTargetChangePossible = null;
                        if (discharging != null)
                        {
                            double? disChargedWeight = GetDischargedWeight(false, taskEntry, eM, acMethod);
                            double actualWeight = disChargedWeight.HasValue ? disChargedWeight.Value : 0;

                            if (OnTaskCallbackCanExecutePostings(sender, e, wrapObject, discharging, acMethod))
                            {
                                using (var dbIPlus = new Database())
                                using (var dbApp = new DatabaseApp(dbIPlus))
                                {
                                    ProdOrderPartslistPos currentBatchPos = null;
                                    if (IsProduction)
                                    {
                                        currentBatchPos = ParentPWMethod<PWMethodProduction>().CurrentProdOrderPartslistPos.FromAppContext<ProdOrderPartslistPos>(dbApp);
                                        // Wenn kein Istwert von der Funktion zurückgekommen, dann berechne Zugangsmenge über die Summe der dosierten Mengen
                                        // Minus der bereits zugebuchten Menge (falls zyklische Zugagnsbuchungen im Hintergrund erfolgten)
                                        OnTaskCallbackCheckQuantity(eM, taskEntry, acMethod, dbApp, dbIPlus, currentBatchPos, ref actualWeight);

                                        bool exceptionHandled = false;
                                        var routeItem = CurrentDischargingDest(dbIPlus, true);
                                        PAProcessModule targetModule = TargetPAModule(dbIPlus); // If Discharging is to Processmodule, then targetSilo ist null
                                        if (routeItem != null && targetModule != null)
                                        {
                                            try
                                            {
                                                if (PrePostQOnDest > FacilityConst.C_ZeroStockCompare)
                                                {
                                                    DoInwardBooking(-PrePostQOnDest, dbApp, routeItem, null, currentBatchPos, e, false);
                                                }

                                                DoInwardBooking(actualWeight, dbApp, routeItem, null, currentBatchPos, e, true);
                                            }
                                            catch (Exception ex)
                                            {
                                                Messages.LogException(this.GetACUrl(), "TaskCallback(20)", ex);
                                                ProcessAlarm.ValueT = PANotifyState.AlarmOrFault;
                                                OnNewAlarmOccurred(ProcessAlarm, new Msg(ex.Message, this, eMsgLevel.Error, PWClassName, "TaskCallback", 1020), true);
                                                discharging.FunctionError.ValueT = PANotifyState.AlarmOrFault;
                                                discharging.OnNewAlarmOccurred(discharging.FunctionError, new Msg(ex.Message, discharging, eMsgLevel.Error, nameof(PAFDischarging), "TaskCallback", 1020), true);
                                                exceptionHandled = true;
                                            }
                                            finally
                                            {
                                                routeItem.Detach();
                                            }
                                        }

                                        if (ParentPWGroup != null)
                                        {
                                            List<IPWNodeReceiveMaterial> previousDosings = PWDosing.FindPreviousDosingsInPWGroup<IPWNodeReceiveMaterial>(this);
                                            if (previousDosings != null)
                                            {
                                                foreach (var pwDosing in previousDosings)
                                                {
                                                    if (   (((ACSubStateEnum)ParentPWGroup.CurrentACSubState).HasFlag(ACSubStateEnum.SMDisThenNextComp) && IsProduction)
                                                        || (((ACSubStateEnum)ParentPWGroup.CurrentACSubState).HasFlag(ACSubStateEnum.SMInterDischarging) && IsTransport)
                                                        )
                                                        pwDosing.ResetDosingsAfterInterDischarging(dbApp);
                                                    else
                                                        pwDosing.SetDosingsCompletedAfterDischarging(dbApp);
                                                }
                                            }
                                        }
                                        if (dbApp.IsChanged)
                                        {
                                            if (exceptionHandled)
                                                dbApp.ACUndoChanges();
                                            else
                                                dbApp.ACSaveChanges();
                                        }
                                    }
                                    else if (IsTransport)
                                    {
                                        if (this.IsSimulationOn && actualWeight <= 0.000001)
                                        {
                                            ACValue acValueTargetQ = acMethod.ParameterValueList.GetACValue("TargetQuantity");
                                            if (acValueTargetQ != null)
                                                actualWeight = acValueTargetQ.ParamAsDouble;
                                        }

                                        var routeItem = CurrentDischargingDest(dbIPlus, true);
                                        PAProcessModule targetModule = TargetPAModule(dbIPlus); // If Discharging is to Processmodule, then targetSilo ist null
                                        if (routeItem != null && targetModule != null)
                                        {
                                            try
                                            {
                                                PAMSilo targetSilo = targetModule as PAMSilo;
                                                Facility inwardFacility = null;
                                                if (targetSilo != null && targetSilo.Facility.ValueT != null && targetSilo.Facility.ValueT.ValueT != null)
                                                {
                                                    Guid facilityId = targetSilo.Facility.ValueT.ValueT.FacilityID;
                                                    inwardFacility = dbApp.Facility.Where(c => c.FacilityID == facilityId).FirstOrDefault();
                                                }

                                                if (IsIntake)
                                                {
                                                    var pwMethod = ParentPWMethod<PWMethodIntake>();
                                                    Picking picking = null;
                                                    DeliveryNotePos notePos = null;
                                                    FacilityBooking fBooking = null;
                                                    if (pwMethod.CurrentPicking != null)
                                                    {
                                                        picking = pwMethod.CurrentPicking.FromAppContext<Picking>(dbApp);
                                                        PickingPos pickingPos = pwMethod.CurrentPickingPos != null ? pwMethod.CurrentPickingPos.FromAppContext<PickingPos>(dbApp) : null;
                                                        if (picking != null && pickingPos != null)
                                                        {
                                                            if (this.IsSimulationOn && actualWeight <= 0.000001 && pickingPos != null)
                                                                actualWeight = pickingPos.TargetQuantityUOM;

                                                            if(PrePostQOnDest > FacilityConst.C_ZeroStockCompare)
                                                            {
                                                                DoInwardBooking(-PrePostQOnDest, dbApp, routeItem, inwardFacility, picking, pickingPos, e, false);
                                                            }

                                                            DoInwardBooking(actualWeight, dbApp, routeItem, inwardFacility, picking, pickingPos, e, true);
                                                        }
                                                    }
                                                    else if (pwMethod.CurrentDeliveryNotePos != null)
                                                    {
                                                        notePos = pwMethod.CurrentDeliveryNotePos.FromAppContext<DeliveryNotePos>(dbApp);
                                                        if (notePos != null)
                                                        {
                                                            if (this.IsSimulationOn && actualWeight <= 0.000001 && notePos != null)
                                                                actualWeight = notePos.TargetQuantityUOM.HasValue ? notePos.TargetQuantityUOM.Value : 0.0;

                                                            if (PrePostQOnDest > FacilityConst.C_ZeroStockCompare)
                                                            {
                                                                DoInwardBooking(-PrePostQOnDest, dbApp, routeItem, inwardFacility, notePos, e, false);
                                                            }

                                                            DoInwardBooking(actualWeight, dbApp, routeItem, inwardFacility, notePos, e, true);
                                                        }
                                                    }
                                                    else if (pwMethod.CurrentFacilityBooking != null)
                                                    {
                                                        fBooking = pwMethod.CurrentFacilityBooking.FromAppContext<FacilityBooking>(dbApp);
                                                        if (fBooking != null)
                                                        {
                                                            if (PrePostQOnDest > FacilityConst.C_ZeroStockCompare)
                                                            {
                                                                DoInwardBooking(-PrePostQOnDest, dbApp, routeItem, fBooking, e, false);
                                                            }
                                                            
                                                            DoInwardBooking(actualWeight, dbApp, routeItem, fBooking, e, true);
                                                        }
                                                    }
                                                }
                                                else if (IsRelocation)
                                                {
                                                    var pwMethod = ParentPWMethod<PWMethodRelocation>();
                                                    Picking picking = null;
                                                    FacilityBooking fBooking = null;
                                                    if (pwMethod.CurrentPicking != null)
                                                    {
                                                        picking = pwMethod.CurrentPicking.FromAppContext<Picking>(dbApp);
                                                        PickingPos pickingPos = pwMethod.CurrentPickingPos != null ? pwMethod.CurrentPickingPos.FromAppContext<PickingPos>(dbApp) : null;
                                                        if (picking != null)
                                                        {
                                                            if (this.IsSimulationOn && actualWeight <= 0.000001 && pickingPos != null)
                                                                actualWeight = pickingPos.TargetQuantityUOM;

                                                            if (PrePostQOnDest > FacilityConst.C_ZeroStockCompare)
                                                            {
                                                                DoInwardBooking(-PrePostQOnDest, dbApp, routeItem, null, picking, pickingPos, e, false);
                                                            }

                                                            DoInwardBooking(actualWeight, dbApp, routeItem, null, picking, pickingPos, e, true);
                                                        }
                                                    }
                                                    else if (pwMethod.CurrentFacilityBooking != null)
                                                    {
                                                        fBooking = pwMethod.CurrentFacilityBooking.FromAppContext<FacilityBooking>(dbApp);
                                                        if (fBooking != null)
                                                        {
                                                            if (PrePostQOnDest > FacilityConst.C_ZeroStockCompare)
                                                            {
                                                                DoInwardBooking(-PrePostQOnDest, dbApp, routeItem, fBooking, e, false);
                                                            }

                                                            DoInwardBooking(actualWeight, dbApp, routeItem, fBooking, e, true);
                                                        }
                                                    }
                                                }
                                                else if (IsLoading)
                                                {
                                                    var pwMethod = ParentPWMethod<PWMethodLoading>();
                                                    Picking picking = null;
                                                    DeliveryNotePos notePos = null;
                                                    if (pwMethod.CurrentPicking != null)
                                                    {
                                                        picking = pwMethod.CurrentPicking.FromAppContext<Picking>(dbApp);
                                                        PickingPos pickingPos = pwMethod.CurrentPickingPos != null ? pwMethod.CurrentPickingPos.FromAppContext<PickingPos>(dbApp) : null;
                                                        if (picking != null && pickingPos != null)
                                                        {
                                                            if (this.IsSimulationOn && actualWeight <= 0.000001 && pickingPos != null)
                                                                actualWeight = pickingPos.TargetQuantityUOM;
                                                            DoOutwardBooking(actualWeight, dbApp, routeItem, picking, pickingPos, e, true);
                                                        }
                                                        else if (pwMethod.CurrentDeliveryNotePos != null)
                                                        {
                                                            notePos = pwMethod.CurrentDeliveryNotePos.FromAppContext<DeliveryNotePos>(dbApp);
                                                            if (notePos != null)
                                                            {
                                                                if (this.IsSimulationOn && actualWeight <= 0.000001 && notePos != null)
                                                                    actualWeight = notePos.TargetQuantityUOM.HasValue ? notePos.TargetQuantityUOM.Value : 0.0; 
                                                                DoOutwardBooking(actualWeight, dbApp, routeItem, notePos, e, true);
                                                            }
                                                        }
                                                    }
                                                }
                                            }
                                            catch (Exception ex)
                                            {
                                                Messages.LogException(this.GetACUrl(), "TaskCallback(21)", ex);
                                                ProcessAlarm.ValueT = PANotifyState.AlarmOrFault;
                                                OnNewAlarmOccurred(ProcessAlarm, new Msg(ex.Message, this, eMsgLevel.Error, PWClassName, "TaskCallback", 1021), true);
                                                discharging.FunctionError.ValueT = PANotifyState.AlarmOrFault;
                                                discharging.OnNewAlarmOccurred(discharging.FunctionError, new Msg(ex.Message, discharging, eMsgLevel.Error, nameof(PAFDischarging), "TaskCallback", 1021), true);
                                            }
                                            finally
                                            {
                                                routeItem.Detach();
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        UnSubscribeToProjectWorkCycle();
                        _LastCallbackResult = e;
                        OnTaskCallbackCompleteCurrentACState();
                    }
                    else if (PWPointRunning != null && eM != null && eM.ResultState == Global.ACMethodResultState.InProcess && taskEntry.State == PointProcessingState.Accepted)
                    {
                        PAProcessModule module = sender.ParentACComponent as PAProcessModule;
                        if (module != null)
                        {
                            PAProcessFunction function = module.GetExecutingFunction<PAProcessFunction>(eM.ACRequestID);
                            if (function != null)
                            {
                                if (function.CurrentACState == ACStateEnum.SMRunning)
                                {
                                    ACEventArgs eventArgs = ACEventArgs.GetVirtualEventArgs("PWPointRunning", VirtualEventArgs);
                                    eventArgs.GetACValue("TimeInfo").Value = RecalcTimeInfo();
                                    PWPointRunning.Raise(eventArgs);
                                }
                            }
                        }
                    }
                    else if (taskEntry.State == PointProcessingState.Rejected)
                    {
                        //ACMethodEventArgs eMethodEventArgs = e as ACMethodEventArgs;
                        //if (eMethodEventArgs != null && eMethodEventArgs.ResultState == Global.ACMethodResultState.Failed)
                        //{
                        //}
                    }
                }
            }
            finally
            {
                _InCallback = false;
            }
        }

        protected virtual bool OnTaskCallbackCanExecutePostings(IACPointNetBase sender, ACEventArgs e, IACObject wrapObject, PAProcessFunction discharging, ACMethod acMethod)
        {
            return true;
        }

        protected virtual void OnTaskCallbackCompleteCurrentACState()
        {
            CurrentACState = ACStateEnum.SMCompleted;
        }
        #endregion


#region Routing
        public static MsgWithDetails DetermineDischargingRoute(Database db, ACComponent acCompFrom, ACComponent acCompTo, 
            out Route route, int searchDepth, 
            Func<gip.core.datamodel.ACClass, gip.core.datamodel.ACClassProperty, Route, bool> deSelector,
            string deSelectionRuleID, bool includeReserved, bool includeAllocated, object[] deSelParams = null, Route previousRoute = null)
        {
            route = null;
            ACComponent routingService = null;
            PAClassAlarmingBase routeableComp = acCompFrom as PAClassAlarmingBase;
            if (routeableComp != null)
                routingService = routeableComp.RoutingService;

            Guid acClassIDCompTo = acCompTo.ComponentClass.ACClassID;

            ACRoutingParameters routingParameters = new ACRoutingParameters()
            {
                RoutingService = routingService,
                Database = db,
                AttachRouteItemsToContext = routingService != null && routingService.IsProxy,
                Direction = RouteDirections.Forwards,
                SelectionRuleID = deSelectionRuleID,
                SelectionRuleParams = deSelParams,
                DBSelector = (c, p, r) => c.ACClassID == acClassIDCompTo,
                DBDeSelector = deSelector,
                MaxRouteAlternativesInLoop = ACRoutingService.DefaultAlternatives,
                IncludeReserved = includeReserved,
                IncludeAllocated = includeAllocated,
                DBRecursionLimit = searchDepth,
                PreviousRoute = previousRoute
            };

            RoutingResult rResult = ACRoutingService.SelectRoutes(acCompFrom, acCompTo, routingParameters);
            if (rResult.Routes == null || !rResult.Routes.Any())
                return new MsgWithDetails { Source = acCompFrom.GetACUrl(), MessageLevel = eMsgLevel.Error, ACIdentifier = "DetermineDischargingRoute(1)", Message = "No route found" };

            route = rResult.Routes.FirstOrDefault();
            return null;
        }


        public enum FindDisRouteResult
        {
            NotFound = 0x00,
            FoundValidRoute = 0x01,
            OccupiedFromOtherOrderBlock = 0x02,
            OccupiedFromOtherOrderWarning = 0x04,
        }

        protected FindDisRouteResult DetermineDischargingRoute(Database db, ACComponent acCompFrom, ACComponent acCompTo,
            int searchDepth,
            Func<gip.core.datamodel.ACClass, gip.core.datamodel.ACClassProperty, Route, bool> deSelector,
            string deSelectionRuleID, object[] deSelParams = null, Route predefinedRoute = null, ACMethod currentActiveMethod = null)
        {
            FindDisRouteResult result = FindDisRouteResult.NotFound;
            Route route = null;
            if (predefinedRoute != null)
            {
                if (!predefinedRoute.AreACUrlInfosSet)
                    predefinedRoute.AttachTo(db);
                var item = predefinedRoute.GetRouteTarget();
                if (item != null && item.TargetACComponent == acCompTo)
                    route = predefinedRoute;
            }

            Route prevRoute = null;
            if (currentActiveMethod != null)
            {
                ACValue acValue = currentActiveMethod.ParameterValueList.GetACValue(nameof(Route));
                if (acValue != null)
                {
                    prevRoute = (Route)acValue.Value;
                    // Try keep same elements from previous root
                    if (prevRoute != null)
                    {
                        // TODO: Pass existing Route to Routing to get a similar Route
                        if (route == null) // Predefined was not set!
                            PWDischarging.DetermineDischargingRoute(db, acCompFrom, acCompTo, out route, searchDepth, deSelector, deSelectionRuleID, true, true, deSelParams, prevRoute);
                        if (route != null)
                        {
                            // Remove same elements from root and test if rest of elements are not occupied
                            Route diffRouteOnDestChange = Route.IntersectRoutesGetDiff(route, prevRoute, true);
                            if (   diffRouteOnDestChange != null 
                                && !ValidateRouteForFuncParam(diffRouteOnDestChange))
                            {
                                // Validation failed, try to search an alternative route
                                route = null;
                                result = FindDisRouteResult.OccupiedFromOtherOrderBlock;
                            }
                            else
                                result = FindDisRouteResult.FoundValidRoute;
                        }
                    }
                }
            }

            if (route == null && result == FindDisRouteResult.NotFound)
            {
                // If there is no predefined route or comparison to previous route failed, try to search a new alternative route
                PWDischarging.DetermineDischargingRoute(db, acCompFrom, acCompTo, out route, searchDepth, deSelector, deSelectionRuleID, ApplicationManager.IncludeReservedOnRoutingSearch, ApplicationManager.IncludeAllocatedOnRoutingSearch, deSelParams);
                if (route != null)
                    result = FindDisRouteResult.FoundValidRoute;
                else if (!ApplicationManager.IncludeReservedOnRoutingSearch || !ApplicationManager.IncludeAllocatedOnRoutingSearch)
                {
                    PWDischarging.DetermineDischargingRoute(db, acCompFrom, acCompTo, out route, searchDepth, deSelector, deSelectionRuleID, true, true, deSelParams);
                    if (route != null)
                    {
                        result = FindDisRouteResult.OccupiedFromOtherOrderWarning;
                        if (!ApplicationManager.RoutingTrySearchAgainIfOnlyWarning)
                            result = FindDisRouteResult.OccupiedFromOtherOrderBlock;
                        else if (_CriticalRouteFoundAcknowledged == 2)
                        {
                            result = FindDisRouteResult.FoundValidRoute;
                            _CriticalRouteFoundAcknowledged = 0;
                        }
                    }
                }
            }

            if (route != null)
            {
                route.Detach(true);
                route.IsPredefinedRoute = predefinedRoute != null && route == predefinedRoute;
                if (result == FindDisRouteResult.NotFound)
                    result = FindDisRouteResult.FoundValidRoute;
            }
            CurrentDischargingRoute = route;
            return result;
        }

        public virtual bool ValidateAndGetCurrentDischargingRouteForParam(ACMethod acMethod, Route shareRoute, out Route route, out Route diffRouteOnDestChange)
        {
            route = CurrentDischargingRoute != null ? CurrentDischargingRoute.Clone() as Route : null;
            diffRouteOnDestChange = null;
            if (acMethod != null && route != null)
            {
                Route prevRoute = shareRoute;
                if (prevRoute == null)
                {
                    ACValue acValue = acMethod.ParameterValueList.GetACValue(nameof(Route));
                    if (acValue != null)
                        prevRoute = (Route)acValue.Value;
                }
                if (prevRoute != null)
                    diffRouteOnDestChange = Route.IntersectRoutesGetDiff(route, prevRoute, true);
            }
            return ValidateRouteForFuncParam(diffRouteOnDestChange != null ? diffRouteOnDestChange : route);
        }

        public virtual bool ValidateAndSetRouteForParam(ACMethod acMethod, Route shareRoute = null, bool setIntersectionOfSharedRoute = false)
        {
            Route route;
            Route diffRouteOnDestChange;
            if (!ValidateAndGetCurrentDischargingRouteForParam(acMethod, shareRoute, out route, out diffRouteOnDestChange))
                return false;
            acMethod[nameof(Route)] = setIntersectionOfSharedRoute && diffRouteOnDestChange != null ? diffRouteOnDestChange : route;
            return route != null;
        }

        public virtual RouteItem CurrentDischargingDest(Database db, bool leaveAttached = false)
        {
            if (CurrentDischargingRoute == null)
                return null;
            RouteItem item = CurrentDischargingRoute.GetRouteTarget();
            //RouteItem item = CurrentDischargingRoute.LastOrDefault();
            if (item == null)
                return null;
            if (!item.AreACUrlInfosSet && db != null && db != core.datamodel.Database.GlobalDatabase)
            {
                item.AttachTo(db);
                item.Detach(true);
            }
            RouteItem clone = item.Clone() as RouteItem;
            if (db != null && leaveAttached)
                clone.AttachTo(db);
            return clone;
        }

        private ACRef<PAMSilo> _CurrentCachedDestinationSilo = null;
        public PAMSilo CurrentCachedDestinationSilo(Database db = null, bool leaveAttached = false)
        {
            if (CurrentDischargingRoute == null)
            {
                _CurrentCachedDestinationSilo = null;
                return null;
            }
            RouteItem lastItem = CurrentDischargingRoute.GetRouteTarget();
            //var lastItem = CurrentDischargingRoute.LastOrDefault();
            if (lastItem == null)
            {
                _CurrentCachedDestinationSilo = null;
                return null;
            }
            if (_CurrentCachedDestinationSilo != null && _CurrentCachedDestinationSilo.ValueT != null)
            {
                if (_CurrentCachedDestinationSilo.ValueT.ComponentClass.ACClassID == lastItem.TargetGuid)
                    return _CurrentCachedDestinationSilo.ValueT;
                _CurrentCachedDestinationSilo.Detach();
                _CurrentCachedDestinationSilo = null;
            }

            RouteItem clone = lastItem.Clone() as RouteItem;
            IACComponent component = clone.TargetACComponent;
            if (component == null && db != null && db != core.datamodel.Database.GlobalDatabase)
            {
                clone.AttachTo(db);
                component = clone.TargetACComponent;
                if (!leaveAttached)
                    clone.Detach(true);
            }

            PAMSilo targetSilo = component as PAMSilo;
            if (targetSilo == null)
                return null;
            _CurrentCachedDestinationSilo = new ACRef<PAMSilo>(targetSilo, this);
            return _CurrentCachedDestinationSilo.ValueT;
        }


        public PAProcessModule TargetPAModule(Database db)
        {
            RouteItem item = CurrentDischargingDest(db, false);
            if (item == null)
                return null;
            PAProcessModule target = item.TargetACComponent as PAProcessModule;
            if (target != null)
                return target;
            if (!item.IsAttached)
                item.AttachTo(db == null ? this.Root.Database : db);
            item.Detach();
            return item.TargetACComponent as PAProcessModule;
        }

        public ACMethod FindParallelDischargingIfRoute()
        {
            PWGroup pwGroup = ParentPWGroup;
            ACMethod exParallelMethod = null;
            PWDischarging parallelDisCharging = RootPW.FindChildComponents<PWDischarging>(c => c is PWDischarging
                                                       && (c as PWDischarging).CurrentACState >= ACStateEnum.SMRunning
                                                       && (c as PWDischarging).CurrentACState < ACStateEnum.SMCompleted
                                                       && (c as PWDischarging).ParentPWGroup.RefACClassOfContentWF == pwGroup.RefACClassOfContentWF
                                                       && (c as PWDischarging).CurrentExecutingFunction != null)
                                                 .FirstOrDefault();
            if (parallelDisCharging != null)
            {
                exParallelMethod = parallelDisCharging.ExecutingACMethod;
                if (exParallelMethod != null)
                {
                    ACValue exValue = exParallelMethod.ParameterValueList.GetACValue(nameof(Route));
                    if (exValue != null && exValue.Value != null)
                        return exParallelMethod;
                }
            }
            return null;
        }

        #endregion


        #region Alarmhandling
        public override void AcknowledgeAlarms()
        {
            NoTargetWait = null;
            CheckIfAutomaticTargetChangePossible = null;
            base.AcknowledgeAlarms();
        }
        #endregion


        #region Misc
        private gip.core.datamodel.ACProgramLog _NewAddedProgramLog = null;
        protected override void OnNewProgramLogAddedToQueue(ACMethod acMethod, gip.core.datamodel.ACProgramLog currentProgramLog)
        {
            if (_NewAddedProgramLog == null
                && CurrentDisEntityID != null
                && CurrentDisEntityID.ValueT != Guid.Empty 
                && IsTransport)
            {
                _NewAddedProgramLog = currentProgramLog;
                ACClassTaskQueue.TaskQueue.ObjectContext.ACChangesExecuted += ACClassTaskQueue_ChangesSaved;
            }
        }

        void ACClassTaskQueue_ChangesSaved(object sender, ACChangesEventArgs e)
        {
            ACClassTaskQueue.TaskQueue.ObjectContext.ACChangesExecuted -= ACClassTaskQueue_ChangesSaved;
            if (e.ChangeType != ACChangesEventArgs.ACChangesType.ACSaveChanges || !e.Succeeded)
            {
                _NewAddedProgramLog = null;
                return;
            }
            if (_NewAddedProgramLog != null)
            {
                if (CurrentDisEntityID.ValueT != Guid.Empty)
                {
                    Guid currentDisEntityID = CurrentDisEntityID.ValueT;
                    gip.core.datamodel.ACProgramLog newAddedProgramLog = _NewAddedProgramLog;
                    short propertyToSet = 0;
                    if (IsIntake)
                    {
                        if (ParentPWMethod<PWMethodIntake>().CurrentPicking != null)
                            propertyToSet = 1;
                        else if (ParentPWMethod<PWMethodIntake>().CurrentDeliveryNotePos != null)
                            propertyToSet = 2;
                    }
                    else if (IsRelocation)
                    {
                        if (ParentPWMethod<PWMethodRelocation>().CurrentPicking != null)
                            propertyToSet = 1;
                        else if (ParentPWMethod<PWMethodRelocation>().CurrentFacilityBooking != null)
                            propertyToSet = 3;
                    }
                    else if (IsLoading)
                    {
                        if (ParentPWMethod<PWMethodLoading>().CurrentPicking != null)
                            propertyToSet = 1;
                        else if (ParentPWMethod<PWMethodLoading>().CurrentDeliveryNotePos != null)
                            propertyToSet = 2;
                    }

                    this.ApplicationManager.ApplicationQueue.Add(() =>
                    //System.Threading.ThreadPool.QueueUserWorkItem((object state) =>
                    {
                        using (DatabaseApp dbApp = new DatabaseApp())
                        {
                            OrderLog orderLog = OrderLog.NewACObject(dbApp, newAddedProgramLog);
                            PickingPos currentDisEntity = dbApp.PickingPos.FirstOrDefault(c => c.PickingPosID == currentDisEntityID);
                            if (propertyToSet == 1)
                            {
                                currentDisEntity.ACClassTaskID = this.ContentTask.ACClassTaskID;
                                orderLog.PickingPosID = currentDisEntityID;
                            }
                            else if (propertyToSet == 2)
                                orderLog.DeliveryNotePosID = currentDisEntityID;
                            else if (propertyToSet == 3)
                                orderLog.FacilityBookingID = currentDisEntityID;
                            dbApp.OrderLog.Add(orderLog);
                            dbApp.ACSaveChanges();
                        }
                        _NewAddedProgramLog = null;
                    });
                }
                else
                    _NewAddedProgramLog = null;
            }
            else
                _NewAddedProgramLog = null;
        }

        public override PAOrderInfo GetPAOrderInfo()
        {
            if (CurrentACState == ACStateEnum.SMIdle || CurrentACState == ACStateEnum.SMBreakPoint)
                return null;
            PAOrderInfo info = null;
            if (CurrentDisEntityID != null && CurrentDisEntityID.ValueT != Guid.Empty)
            {
                info = new PAOrderInfo();
                if (IsIntake)
                {
                    if (ParentPWMethod<PWMethodIntake>().CurrentPicking != null)
                        info.Add(PickingPos.ClassName, CurrentDisEntityID.ValueT);
                    else if (ParentPWMethod<PWMethodIntake>().CurrentDeliveryNotePos != null)
                        info.Add(DeliveryNotePos.ClassName, CurrentDisEntityID.ValueT);
                }
                else if (IsRelocation)
                {
                    if (ParentPWMethod<PWMethodRelocation>().CurrentPicking != null)
                        info.Add(PickingPos.ClassName, CurrentDisEntityID.ValueT);
                    else if (ParentPWMethod<PWMethodRelocation>().CurrentFacilityBooking != null)
                        info.Add(FacilityBooking.ClassName, CurrentDisEntityID.ValueT);
                }
                else if (IsLoading)
                {
                    if (ParentPWMethod<PWMethodLoading>().CurrentPicking != null)
                        info.Add(PickingPos.ClassName, CurrentDisEntityID.ValueT);
                    else if (ParentPWMethod<PWMethodLoading>().CurrentDeliveryNotePos != null)
                        info.Add(DeliveryNotePos.ClassName, CurrentDisEntityID.ValueT);
                }
            }
            else if (ParentPWGroup != null)
            {
                return ParentPWGroup.GetPAOrderInfo();
            }
            return null;
        }
        #endregion


        #region Weighing
        public PAEScaleGravimetric GravimetricScale
        {
            get
            {
                IPAMContScale pamScale = ParentPWGroup != null ? ParentPWGroup.AccessedProcessModule as IPAMContScale : null;
                if (pamScale == null)
                {
                    if (IsTransport)
                    {
                        PWDischarging otherActivePWDis = RootPW.FindChildComponents<PWDischarging>(c => c is PWDischarging
                                                                    && c != this
                                                                    && (c as PWDischarging).CurrentACState > ACStateEnum.SMIdle
                                                                    && (c as PWDischarging).ParentPWGroup != null
                                                                    && (c as PWDischarging).ParentPWGroup.AccessedProcessModule is IPAMContScale)
                            .FirstOrDefault();
                        if (otherActivePWDis != null)
                            pamScale = otherActivePWDis.ParentPWGroup.AccessedProcessModule as IPAMContScale;
                    }
                }
                return pamScale?.Scale;
            }
        }

        protected virtual double? GetDischargedWeight(bool getDefaultValueIfSim, IACTask taskEntry = null, ACMethodEventArgs eM = null, ACMethod acMethod = null)
        {
            double? disChargedWeight = null;
            if (taskEntry != null && eM != null)
            {
                var acValue = eM.GetACValue("ActualQuantity");
                if (acValue != null)
                {
                    disChargedWeight = acValue.ParamAsDouble;
                    if (Math.Abs(disChargedWeight.Value) <= double.Epsilon)
                        disChargedWeight = null;
                }
            }
            if (disChargedWeight.HasValue)
                return disChargedWeight;

            PAEScaleGravimetric scale = GravimetricScale;
            PAEScaleTotalizing totalizingScale = scale as PAEScaleTotalizing;
            if (scale != null)
            {
                totalizingScale = scale as PAEScaleTotalizing;
                if (totalizingScale != null)
                    disChargedWeight = totalizingScale.TotalActualWeight.ValueT - scale.StoredWeightForPosting.ValueT;
                else
                    // Negative Weighing
                    disChargedWeight = scale.StoredWeightForPosting.ValueT - scale.ActualWeight.ValueT;
            }
            if ((!disChargedWeight.HasValue || Math.Abs(disChargedWeight.Value) <= double.Epsilon))
            {
                if (IsSimulationOn)
                {
                    if (getDefaultValueIfSim)
                        disChargedWeight = 0.001;
                    else if (acMethod != null)
                    {
                        var acValue = acMethod.ParameterValueList.GetACValue("TargetQuantity");
                        if (acValue != null)
                        {
                            disChargedWeight = acValue.ParamAsDouble;
                            if (Math.Abs(disChargedWeight.Value) <= double.Epsilon)
                            {
                                disChargedWeight = null;
                            }
                        }
                    }
                }
                else
                {
                    PAFDischarging discharging = ParentPWGroup != null && taskEntry != null ? ParentPWGroup.GetExecutingFunction<PAFDischarging>(taskEntry.RequestID) : CurrentExecutingFunction;
                    if (discharging != null)
                    {
                        ACMethod acMethod2;
                        MsgWithDetails msgError;
                        PAProcessFunction.CompleteResult result = discharging.ReceiveACMethodResult(out acMethod2, out msgError);
                        if (result == PAProcessFunction.CompleteResult.Succeeded && acMethod2 != null)
                        {
                            var acValue = acMethod2.ResultValueList.GetACValue("ActualQuantity");
                            if (acValue != null)
                                disChargedWeight = acValue.ParamAsDouble;
                        }
                    }
                    if (getDefaultValueIfSim && IsSimulationOn && (!disChargedWeight.HasValue || Math.Abs(disChargedWeight.Value) <= double.Epsilon))
                        disChargedWeight = 0.001;
                }
            }
            return disChargedWeight;
        }

        protected virtual Weighing InsertNewWeighingIfAlibi(DatabaseApp dbApp, double actualWeight, ACEventArgs e)
        {
            Weighing weighing = null;
            PAEScaleGravimetric scale = null;
            string identNr = null;
            if (e != null)
            {
                var paramLfdNr = e.GetACValue("GaugeCode");
                if (paramLfdNr != null)
                    identNr = paramLfdNr.ParamAsString;
            }
            if (String.IsNullOrEmpty(identNr))
            {
                scale = GravimetricScale;
                PAEScaleCalibratable calibratableScale = scale as PAEScaleCalibratable;
                if (calibratableScale != null && calibratableScale.AlibiNo != null)
                    identNr = calibratableScale.AlibiNo.ValueT;
            }

            if (!String.IsNullOrEmpty(identNr))
            {
                string secondaryKey = Root.NoManager.GetNewNo(dbApp, typeof(Weighing), Weighing.NoColumnName, Weighing.FormatNewNo, this);
                weighing = Weighing.NewACObject(dbApp, null, secondaryKey);
                weighing.IdentNr = identNr;
                weighing.Weight = actualWeight;
                if (scale == null)
                    scale = GravimetricScale;
                if (scale != null)
                    weighing.VBiACClassID = scale.ComponentClass.ACClassID;
            }
            return weighing;
        }

        protected virtual void RememberWeightOnRunDischarging(bool isNewStart)
        {
            PAEScaleGravimetric scale = GravimetricScale;
            if (scale != null)
            {
                if (scale is PAEScaleTotalizing)
                    scale.StoredWeightForPosting.ValueT = isNewStart ? 0.0 : (scale as PAEScaleTotalizing).TotalActualWeight.ValueT;
                else
                    scale.StoredWeightForPosting.ValueT = isNewStart ? 0.0 : scale.ActualWeight.ValueT;
            }
        }
        #endregion


        #region User-Interaction-Methods

        //#region Cancel Component
        //[ACMethodInteraction("", "en{'Cancel Discharging'}de{'Entleerung nicht mehr durchführen'}", 800, true)]
        //public virtual void CancelDischarging()
        //{
        //    if (!IsEnabledCancelDischarging())
        //        return;
        //    AcknowledgeAlarms();
        //    NoTargetFoundForDischarging.ValueT = 2;
        //}

        //public virtual bool IsEnabledCancelDischarging()
        //{
        //    return NoTargetFoundForDischarging.ValueT == 1;
        //}

        //public static bool AskCancelDischarging(IACComponent acComponent)
        //{
        //    if (acComponent == null)
        //        return false;
        //    return acComponent.Messages.Question(acComponent, "Question50021", Global.MsgResult.Yes) == Global.MsgResult.Yes;
        //}

        //#endregion

        #region Reset
        public override void Reset()
        {
            if (CurrentDischargingRoute != null)
            {
                _CurrentDischargingRoute = null;
            }

            ClearMyConfiguration();
            NoTargetWait = null;
            IsWaitingOnTarget = false;
            CheckIfAutomaticTargetChangePossible = null;
            UnSubscribeToProjectWorkCycle();

            base.Reset();
        }

        public override bool IsEnabledReset()
        {
            if (!(this._InCallback && CurrentACState == ACStateEnum.SMCompleted) 
                && this.TaskSubscriptionPoint.ConnectionList.Any())
            {
                foreach (var entry in this.TaskSubscriptionPoint.ConnectionList)
                {
                    var ACComponent = entry.ValueT;
                    if (!ACComponent.IsProxy)
                    {
                        foreach (var child in ACComponent.ACComponentChilds)
                        {
                            PAProcessFunction function = child as PAProcessFunction;
                            if (function != null && function.CurrentACState != ACStateEnum.SMIdle)
                                return false;
                        }
                    }
                }
            }
            return base.IsEnabledReset();
        }

        #endregion

        #region Extra-Target
        [ACMethodInteraction("", "en{'Enter extra destination'}de{'Sonderziel eingeben'}", 400, true)]
        public virtual void EnterExtraDisTargetDest()
        {
        }

        public virtual bool IsEnabledEnterExtraDisTargetDest()
        {
            PWGroupVB pwGroupVB = ParentPWGroup as PWGroupVB;
            if (pwGroupVB == null || RootPW == null)
                return false;
            string acUrlExtraDisDest;
            return    (   ((ACSubStateEnum)pwGroupVB.CurrentACSubState).HasFlag(ACSubStateEnum.SMEmptyingMode)
                        || ((ACSubStateEnum)pwGroupVB.CurrentACSubState).HasFlag(ACSubStateEnum.SMDisThenNextComp)
                        || ((ACSubStateEnum)pwGroupVB.CurrentACSubState).HasFlag(ACSubStateEnum.SMLastBatchEndOrderEmptyingMode)
                        || ((ACSubStateEnum)RootPW.CurrentACSubState).HasFlag(ACSubStateEnum.SMEmptyingMode)
                        || ((ACSubStateEnum)RootPW.CurrentACSubState).HasFlag(ACSubStateEnum.SMDisThenNextComp)
                        || ((ACSubStateEnum)RootPW.CurrentACSubState).HasFlag(ACSubStateEnum.SMLastBatchEndOrderEmptyingMode))
                    && IsAlarmActive(ProcessAlarm) != null
                    && (!pwGroupVB.IsExtraDisTargetEntered(out acUrlExtraDisDest) || pwGroupVB.ExtraDisTargetComp == null);
        }

        public static async Task<bool> AskUserEnterExtraDisTargetDest(IACComponent acComponent)
        {
            if (acComponent == null)
                return false;
            await PWMethodVBBase.EnterExtraDisTargetDest(acComponent.ParentACComponent);
            return true;
        }

        [ACMethodInteraction("Process", "en{'Allow occupied Route'}de{'Erlaube belegte Route'}", 401, true)]
        public void CriticalRouteAck()
        {
            if (!IsEnabledCriticalRouteAck())
                return;
            _CriticalRouteFoundAcknowledged = 2;
        }

        public virtual bool IsEnabledCriticalRouteAck()
        {
            return _CriticalRouteFoundAcknowledged == 1;
        }
        #endregion


        #endregion

        #region Planning and Testing
        protected override void DumpPropertyList(XmlDocument doc, XmlElement xmlACPropertyList, ref DumpStats dumpStats)
        {
            base.DumpPropertyList(doc, xmlACPropertyList, ref dumpStats);

            XmlElement xmlChild = xmlACPropertyList["LastTargets"];
            if (xmlChild == null)
            {
                xmlChild = doc.CreateElement("LastTargets");
                if (xmlChild != null)
                {
                    var lastTargets = LastTargets;
                    if (lastTargets == null || !lastTargets.Any())
                        xmlChild.InnerText = "null";
                    else
                    {
                        int i = 0;
                        StringBuilder sb = new StringBuilder();
                        foreach (var element in lastTargets)
                        {
                            sb.AppendFormat("{0}:{1}|", i, element.ToString());
                        }
                        xmlChild.InnerText = sb.ToString();
                    }
                }
                xmlACPropertyList.AppendChild(xmlChild);
            }

            xmlChild = xmlACPropertyList["CacheModuleDestinations"];
            if (xmlChild == null)
            {
                xmlChild = doc.CreateElement("CacheModuleDestinations");
                if (xmlChild != null)
                {
                    var cachedModDest = CacheModuleDestinations;
                    if (cachedModDest == null || !cachedModDest.Any())
                        xmlChild.InnerText = "null";
                    else
                    {
                        int i = 0;
                        StringBuilder sb = new StringBuilder();
                        foreach (var element in cachedModDest)
                        {
                            sb.AppendFormat("{0}:{1}|", i, element.ToString());
                        }
                        xmlChild.InnerText = sb.ToString();
                    }
                }
                xmlACPropertyList.AppendChild(xmlChild);
            }

            xmlChild = xmlACPropertyList["NoTargetWait"];
            if (xmlChild == null)
            {
                xmlChild = doc.CreateElement("NoTargetWait");
                if (xmlChild != null)
                    xmlChild.InnerText = NoTargetWait.HasValue ? NoTargetWait.Value.ToString() : "null";
                xmlACPropertyList.AppendChild(xmlChild);
            }

            xmlChild = xmlACPropertyList["NoTargetLongWait"];
            if (xmlChild == null)
            {
                xmlChild = doc.CreateElement("NoTargetLongWait");
                if (xmlChild != null)
                    xmlChild.InnerText = NoTargetLongWait.HasValue ? NoTargetLongWait.Value.ToString() : "null";
                xmlACPropertyList.AppendChild(xmlChild);
            }

            xmlChild = xmlACPropertyList["CheckIfAutomaticTargetChangePossible"];
            if (xmlChild == null)
            {
                xmlChild = doc.CreateElement("CheckIfAutomaticTargetChangePossible");
                if (xmlChild != null)
                    xmlChild.InnerText = CheckIfAutomaticTargetChangePossible.HasValue ? CheckIfAutomaticTargetChangePossible.Value.ToString() : "null";
                xmlACPropertyList.AppendChild(xmlChild);
            }

            xmlChild = xmlACPropertyList["IsWaitingOnTarget"];
            if (xmlChild == null)
            {
                xmlChild = doc.CreateElement("IsWaitingOnTarget");
                if (xmlChild != null)
                    xmlChild.InnerText = IsWaitingOnTarget.ToString();
                xmlACPropertyList.AppendChild(xmlChild);
            }

            xmlChild = xmlACPropertyList["SkipIfNoComp"];
            if (xmlChild == null)
            {
                xmlChild = doc.CreateElement("SkipIfNoComp");
                if (xmlChild != null)
                    xmlChild.InnerText = SkipIfNoComp.ToString();
                xmlACPropertyList.AppendChild(xmlChild);
            }

            xmlChild = xmlACPropertyList["SkipPredCount"];
            if (xmlChild == null)
            {
                xmlChild = doc.CreateElement("SkipPredCount");
                if (xmlChild != null)
                    xmlChild.InnerText = SkipPredCount.ToString();
                xmlACPropertyList.AppendChild(xmlChild);
            }

            xmlChild = xmlACPropertyList["LimitToMaxCapOfDest"];
            if (xmlChild == null)
            {
                xmlChild = doc.CreateElement("LimitToMaxCapOfDest");
                if (xmlChild != null)
                    xmlChild.InnerText = LimitToMaxCapOfDest.ToString();
                xmlACPropertyList.AppendChild(xmlChild);
            }

            xmlChild = xmlACPropertyList["PrePostQOnDest"];
            if (xmlChild == null)
            {
                xmlChild = doc.CreateElement("PrePostQOnDest");
                if (xmlChild != null)
                    xmlChild.InnerText = PrePostQOnDest.ToString();
                xmlACPropertyList.AppendChild(xmlChild);
            }

            xmlChild = xmlACPropertyList["NoPostingOnRelocation"];
            if (xmlChild == null)
            {
                xmlChild = doc.CreateElement("NoPostingOnRelocation");
                if (xmlChild != null)
                    xmlChild.InnerText = NoPostingOnRelocation.ToString();
                xmlACPropertyList.AppendChild(xmlChild);
            }
        }
        #endregion

        #endregion
    }
}
