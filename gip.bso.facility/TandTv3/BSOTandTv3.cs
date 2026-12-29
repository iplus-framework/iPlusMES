using gip.core.autocomponent;
using gip.core.datamodel;
using gip.mes.autocomponent;
using gip.mes.datamodel;
using gip.mes.facility;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using static gip.core.datamodel.Global;
using TandTv3 = gip.mes.facility.TandTv3;

namespace gip.bso.facility
{
    /// <summary>
    /// Businessobject or App for track &amp; trace (lot tracking) in facility management.
    /// It traces which lots/batches were used to produce a lot (backward tracking) and which lots were produced out of a lot (forward tracking) and shows the result as a graph and in data tabs.
    /// Each executed tracking is stored as a TandTv3FilterTracking record. To search saved trackings use the FilterList property (navigation over TandTv3FilterTracking) and set SelectedFilter; assigning a filter automatically re-executes its tracking in the background.
    /// To start a new tracking set the filter fields: SelectedItemType (start item type, e.g. FacilityBooking), FilterSearchNo (number of the booking/lot), SelectedTrackingStyle (direction: backward/forward), FilterDateFrom/FilterDateTo (optional period) and FilterRecalcAgain (force recalculation).
    /// Then call SearchFilter() which creates a new TandTv3FilterTracking from these fields and runs the tracking via the TandTv3Manager in a background worker.
    /// The result is copied to the Result property (TandTResult) and distributed to the list properties: TandTMixPointList (lot formation steps), DeliveryNoteList, FacilityChargeList and the lab order lists (ACObjectWithLabOrderList, LabOrderList, LabOrderPosList). The graph edges are in AvailableTandTEdges.
    /// After changing the display types (DisplayTypeList, toggle inclusion with SwitchDisplayType()) call Filter() to recalculate and redraw the graph with the included display groups.
    /// Search() refreshes the list of saved trackings and re-executes the tracking of the current filter. Load() repeats the last tracking with recalculation (sets FilterRecalcAgain = true).
    /// Delete() deletes the result of the selected tracking. DeleteAllCacheDlg() deletes all cached tracking results after a confirmation dialog.
    /// Save() stores changes of the current filter record.
    /// ShowDetails(TandTPointPresenter) opens the detail dialog of a graph node. RecalcEdgesRoute() recalculates the edge routing of the graph (crossing avoidance can be enabled with UseEdgesRouting).
    /// This BSO implements IFactoryTandTPointPresenterComponent and creates TandTPointPresenter components for the graph nodes. With Clone() a copy of this BSO with the same result can be started (e.g. to show a tracking as report).
    /// Visit the https://github.com/search?q=org%3Aiplus-framework%20BSOTandTv3&amp;type=code on github to read the source code and get a full understanding, or use the github MCP API and search for the class name.
    /// </summary>
    [ACClassInfo(Const.PackName_VarioFacility, "en{'Tracking and Tracing'}de{'Verfolgung/Rückverfolgung'}", Global.ACKinds.TACBSO, Global.ACStorableTypes.NotStorable, true, true, "",
        Description = @"Businessobject or App for track & trace (lot tracking) in facility management.
        It traces which lots/batches were used to produce a lot (backward tracking) and which lots were produced out of a lot (forward tracking) and shows the result as a graph and in data tabs.
        Each executed tracking is stored as a TandTv3FilterTracking record. To search saved trackings use the FilterList property (navigation over TandTv3FilterTracking) and set SelectedFilter; assigning a filter automatically re-executes its tracking in the background.
        To start a new tracking set the filter fields: SelectedItemType (start item type, e.g. FacilityBooking), FilterSearchNo (number of the booking/lot), SelectedTrackingStyle (direction: backward/forward), FilterDateFrom/FilterDateTo (optional period) and FilterRecalcAgain (force recalculation).
        Then call SearchFilter() which creates a new TandTv3FilterTracking from these fields and runs the tracking via the TandTv3Manager in a background worker.
        The result is copied to the Result property (TandTResult) and distributed to the list properties: TandTMixPointList (lot formation steps), DeliveryNoteList, FacilityChargeList and the lab order lists (ACObjectWithLabOrderList, LabOrderList, LabOrderPosList). The graph edges are in AvailableTandTEdges.
        After changing the display types (DisplayTypeList, toggle inclusion with SwitchDisplayType()) call Filter() to recalculate and redraw the graph with the included display groups.
        Search() refreshes the list of saved trackings and re-executes the tracking of the current filter. Load() repeats the last tracking with recalculation (sets FilterRecalcAgain = true).
        Delete() deletes the result of the selected tracking. DeleteAllCacheDlg() deletes all cached tracking results after a confirmation dialog.
        Save() stores changes of the current filter record.
        ShowDetails(TandTPointPresenter) opens the detail dialog of a graph node. RecalcEdgesRoute() recalculates the edge routing of the graph (crossing avoidance can be enabled with UseEdgesRouting).
        This BSO implements IFactoryTandTPointPresenterComponent and creates TandTPointPresenter components for the graph nodes. With Clone() a copy of this BSO with the same result can be started (e.g. to show a tracking as report).
        Visit the https://github.com/search?q=org%3Aiplus-framework%20BSOTandTv3&type=code on github to read the source code and get a full understanding, or use the github MCP API and search for the class name.
        ")]
    [ACQueryInfo(Const.PackName_VarioFacility, Const.QueryPrefix + "BSOTandTv3", "en{'Tracking and Tracing'}de{'Verfolgung/Rückverfolgung'}", typeof(TandTv3FilterTracking), TandTv3FilterTracking.ClassName, "ItemSystemNo", "StartTime")]
    [ACClassConstructorInfo(
       new object[]
       {
            new object[] { "TrackingFilter", Global.ParamOption.Optional, typeof(TandTv3FilterTracking) }
       }
   )]
    public class BSOTandTv3 : ACBSOvbNav, IFactoryTandTPointPresenterComponent
    {
        #region constants
        public const string BGWorkerMehtod_DoSearch = @"DoSearch";
        public const string BGWorkerMehtod_DoSelect = @"DoSelect";
        public const string BGWorkerMehtod_DoDelete = @"DoDelete";
        public const string BGWorkerMehtod_DoDeleteCache = @"DoDeleteCache";
        public const string BGWorkerMehtod_DoRewrawGraph = @"DoRewrawGraph";
        public const bool BuildGraphic = false;
        #endregion

        #region Properties
        public TandTv3.TandTResult Result { get; set; }

        public Guid ActualGraphJobID { get; set; }

        private IACObject _GraphItem;
        [ACPropertyInfo(9999, "CurrentTandTPoint", "en{'CurrentTandTPoint'}de{'CurrentTandTPoint'}", Description = "Graph node currently selected in the tracking graph (IACObject).")]

        public IACObject GraphItem
        {
            get
            {
                return _GraphItem;
            }
            set
            {
                if (_GraphItem != value)
                {
                    _GraphItem = value;
                    OnPropertyChanged(nameof(GraphItem));
                }
            }
        }


        private GraphAction _SelectedGraphAction;
        [ACPropertyInfo(9999, "SelectedGraphAction", "en{'SelectedGraphAction'}de{'SelectedGraphAction'}", Description = "Current action for the graph control (start progress, init graph surface, recalculate edges, clean up graph).")]
        public GraphAction SelectedGraphAction
        {
            get
            {
                return _SelectedGraphAction;
            }
            set
            {
                _SelectedGraphAction = value;
                OnPropertyChanged(nameof(SelectedGraphAction));
            }
        }

        #endregion

        #region c´tors
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="acType">Type of the ac.</param>
        /// <param name="content">The content.</param>
        /// <param name="parentACObject">The parent AC object.</param>
        /// <param name="parameter">The parameter.</param>
        /// <param name="acIdentifier">The ac identifier.</param>
        public BSOTandTv3(gip.core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
            : base(acType, content, parentACObject, parameter, acIdentifier)
        {
            TandTPointPresenterClass = Root.Database.ContextIPlus.GetACType(typeof(TandTPointPresenter));
            DummyClass = Root.Database.ContextIPlus.GetACType(Const.UnknownClass);
            AllGeneratedTandTPointPresenterComponents = new List<TandTPointPresenter>();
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


            _TandTv3Manager = gip.mes.facility.TandTv3Manager.ACRefToServiceInstance(this);
            if (_TandTv3Manager == null)
                throw new Exception("TandTv3Manager not configured");

            _RoutingService = ACRoutingService.ACRefToServiceInstance(this);

            GraphCommand = new GraphCommand(DatabaseApp, this, RoutingService);

            // Warmup for components in graph
            // TandTv3Manager.CallFactoryComponents(this);

            AccessPrimary.NavSearch(DatabaseApp);
            AccessPrimary.Selected = ParameterValue(gip.mes.facility.TandTv3Manager.SearchModel_ParamValueKey) as TandTv3FilterTracking;

            _ = Init();

            //Test();
            return true;
        }

        private async Task Init()
        {
            if (SelectedFilter != null)
            {
                if (!SelectedFilter.IsReport)
                {
                    WriteFilter(SelectedFilter);
                    SelectedGraphAction = GraphAction.StartGraphProgress;
                    BackgroundWorker.RunWorkerAsync(BGWorkerMehtod_DoSearch);
                    await ShowDialogAsync(this, DesignNameProgressBar);
                }
            }
            else
            {
                SelectedFilter = FilterList.FirstOrDefault();
            }
            ActiveTandTObjects = new List<IACObject>();
            ActiveTandTPaths = new List<IACObject>();
            InitSelectionManger(Const.SelectionManagerCDesign_ClassName);
        }


        public override async Task<bool> ACDeInit(bool deleteACClassTask = false)
        {
            DoItemsClear();

            gip.mes.facility.TandTv3Manager.DetachACRefFromServiceInstance(this, _TandTv3Manager);
            _TandTv3Manager = null;

            Result = null;
            _AccessPrimary.NavSearchExecuting -= _AccessPrimary_NavSearchExecuting;

            ACRoutingService.DetachACRefFromServiceInstance(this, _RoutingService);
            _RoutingService = null;

            return await base.ACDeInit(deleteACClassTask);
        }

        #endregion

        #region BSO -> Clone

        public override object Clone()
        {
            ACValueList parameter = new ACValueList();
            TandTv3FilterTracking filterTracking = DatabaseApp.TandTv3FilterTracking.FirstOrDefault(c => c.TandTv3FilterTrackingID == SelectedFilter.TandTv3FilterTrackingID);
            filterTracking.IsReport = true;
            parameter.Add(new ACValue(gip.mes.facility.TandTv3Manager.SearchModel_ParamValueKey, filterTracking));
            BSOTandTv3 clone = FactoryTandTBSO(parameter);
            CloneJob(clone);
            return clone;
        }

        public virtual BSOTandTv3 FactoryTandTBSO(ACValueList acValueList)
        {
            return (ParentACComponent as ACComponent).StartComponent(this.ACType as core.datamodel.ACClass, this.Content, acValueList, Global.ACStartTypes.Automatic, IsProxy) as BSOTandTv3;
        }

        public virtual void CloneJob(BSOTandTv3 clone)
        {
            clone.Result = Result;
        }

        #endregion

        #region BSO overrides

        protected override bool HandleExecuteACMethod(out object result, AsyncMethodInvocationMode invocationMode, string acMethodName, gip.core.datamodel.ACClassMethod acClassMethod, params object[] acParameter)
        {
            result = null;
            switch (acMethodName)
            {
                case nameof(DeleteAllCacheDlg):
                    DeleteAllCacheDlg();
                    return true;
                case nameof(IsEnabledDeleteAllCacheDlg):
                    result = IsEnabledDeleteAllCacheDlg();
                    return true;
                case nameof(SwitchDisplayType):
                    SwitchDisplayType();
                    return true;
                case nameof(IsEnabledSwitchDisplayType):
                    result = IsEnabledSwitchDisplayType();
                    return true;
                case nameof(Save):
                    result = Save();
                    return true;
                case nameof(IsEnabledSave):
                    result = IsEnabledSave();
                    return true;
                case nameof(Filter):
                    Filter();
                    return true;
                case nameof(IsEnabledFilter):
                    result = IsEnabledFilter();
                    return true;
                case nameof(SearchFilter):
                    result = SearchFilter();
                    return true;
                case nameof(IsEnabledSearchFilter):
                    result = IsEnabledSearchFilter();
                    return true;
                case nameof(Search):
                    result = Search();
                    return true;
                case nameof(IsEnabledSearch):
                    result = IsEnabledSearch();
                    return true;
                case nameof(Delete):
                    result = Delete();
                    return true;
                case nameof(IsEnabledDelete):
                    result = IsEnabledDelete();
                    return true;
                case nameof(Load):
                    result = Load(acParameter != null && acParameter.Count() == 1 ? (Boolean)acParameter[0] : false);
                    return true;
                case nameof(IsEnabledLoad):
                    result = IsEnabledLoad();
                    return true;
                case nameof(ShowDetails):
                    result = ShowDetails((gip.bso.facility.TandTPointPresenter)acParameter[0]);
                    return true;
                case nameof(RecalcEdgesRoute):
                    RecalcEdgesRoute();
                    return true;
                case nameof(ShowLaborInfoForDn):
                    ShowLaborInfoForDn();
                    return true;
                case nameof(IsEnabledShowLaborInfoForDn):
                    result = IsEnabledShowLaborInfoForDn();
                    return true;
            }
            return base.HandleExecuteACMethod(out result, invocationMode, acMethodName, acClassMethod, acParameter);
        }

        public override IEnumerable<string> GetPropsToObserveForIsEnabled(string acMethodName)
        {
            switch (acMethodName)
            {
                case nameof(DeleteAllCacheDlg):
                case nameof(IsEnabledDeleteAllCacheDlg):
                    return Array.Empty<string>();
                case nameof(SwitchDisplayType):
                case nameof(IsEnabledSwitchDisplayType):
                    return Array.Empty<string>();
                case nameof(Filter):
                case nameof(IsEnabledFilter):
                    return new[] { nameof(Result) };
                case nameof(SearchFilter):
                case nameof(IsEnabledSearchFilter):
                    return new[] { nameof(FilterSearchNo) };
                case nameof(Search):
                case nameof(IsEnabledSearch):
                    return new[] { nameof(FilterSearchNo) };
                case nameof(Delete):
                case nameof(IsEnabledDelete):
                    return new[] { nameof(SelectedFilter) };
                case nameof(Load):
                case nameof(IsEnabledLoad):
                    return new[] { nameof(FilterSearchNo) };
                case nameof(ShowDetails):
                    return new[] { nameof(InitState) };
                case nameof(RecalcEdgesRoute):
                    return new[] { nameof(InitState) };
                case nameof(ShowLaborInfoForDn):
                case nameof(IsEnabledShowLaborInfoForDn):
                    return new[] { nameof(SelectedDeliveryNote) };
                case nameof(Test):
                    return new[] { nameof(InitState) };
                default:
                    return base.GetPropsToObserveForIsEnabled(acMethodName);
            }
        }

        #endregion

        #region Managers

        protected ACRef<ITandTv3Manager> _TandTv3Manager = null;
        protected ITandTv3Manager TandTv3Manager
        {
            get
            {
                if (_TandTv3Manager == null)
                    return null;
                return _TandTv3Manager.ValueT;
            }
        }

        #region Managers -> SelectionManager
        private ACRef<VBBSOSelectionManager> _SelectionManager;
        public VBBSOSelectionManager SelectionManager
        {
            get
            {
                if (_SelectionManager != null)
                    return _SelectionManager.ValueT;
                return null;
            }
        }

        private bool _IsSelectionManagerInitialized = false;

        private void InitSelectionManger(string acIdentifier)
        {
            if (_IsSelectionManagerInitialized || SelectionManager != null)
                return;

            var childComp = GetChildComponent(acIdentifier) as VBBSOSelectionManager;
            if (childComp == null)
                childComp = StartComponent(acIdentifier, this, null) as VBBSOSelectionManager;

            if (childComp == null)
                return;

            _SelectionManager = new ACRef<VBBSOSelectionManager>(childComp, this);

            SelectionManager.PropertyChanged += SelectionManager_PropertyChanged;

            _IsSelectionManagerInitialized = true;
        }

        private void SelectionManager_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            VBBSOSelectionManager selectionManager = sender as VBBSOSelectionManager;
            if (e.PropertyName == "SelectedACObject")
                if (selectionManager.SelectedACObject != null)
                {
                    if (selectionManager.SelectedACObject is TandTEdge)
                    {
                        var activePaths = ActiveTandTPaths.ToList();
                        if (!activePaths.Contains(selectionManager.SelectedACObject))
                            activePaths.Add(selectionManager.SelectedACObject);
                        else
                            activePaths.Remove(selectionManager.SelectedACObject);
                        ActiveTandTPaths = activePaths;
                    }
                    else if (selectionManager.SelectedACObject is IACObject)
                    {
                        var activeObjects = ActiveTandTPaths.ToList();
                        if (!activeObjects.Contains(selectionManager.SelectedACObject))
                            activeObjects.Add(selectionManager.SelectedACObject);
                        else
                            activeObjects.Remove(selectionManager.SelectedACObject);
                        ActiveTandTObjects = activeObjects;
                    }
                }
                else
                {
                    ActiveTandTObjects = new List<IACObject>();
                    ActiveTandTObjects = new List<IACObject>();
                }

            //Console.WriteLine(string.Format(@"SelectionManager_PropertyChanged:{0}", e.PropertyName));
            //Console.WriteLine((sender as VBBSOSelectionManager).SelectedACObject.ToString());
            //Console.WriteLine("-----------------------");
        }
        #endregion

        public GraphCommand GraphCommand { get; private set; }

        #endregion

        #region IACObject overrides

        #endregion

        #region IFactoryTandTPointPresenterComponent

        public gip.core.datamodel.ACClass TandTPointPresenterClass { get; set; }
        public gip.core.datamodel.ACClass DummyClass { get; set; }

        public List<TandTPointPresenter> AllGeneratedTandTPointPresenterComponents { get; set; }

        //TODO: clean up this method
        public static int ComponentNo = 0;
        public TandTPointPresenter FactoryComponent(Guid jobID, MDTrackingStartItemTypeEnum itemType, TandTv3Point mixPoint, Guid? representMixPointID, Guid acObjectID, IACObject content)
        {
            TandTPointPresenter component =
                AllGeneratedTandTPointPresenterComponents
                .FirstOrDefault(c =>
                    c.ACObjectID == acObjectID
                    && c.JobIds.Contains(jobID));
            if (component == null)
            {
                component = new TandTPointPresenter(content, this) { ACIdentifier = "TandTPP" + ComponentNo };
                ComponentNo++;

                lock (AllGeneratedTandTPointPresenterComponents)
                {
                    AllGeneratedTandTPointPresenterComponents.Add(component);
                }
                component.ItemType = itemType.ToString();
                if (mixPoint != null)
                    component.MixPointIds.Add(mixPoint.MixPointID);
                component.RepresentMixPointID = representMixPointID;
                component.ACObjectID = acObjectID;
            }
            if (!component.JobIds.Contains(jobID))
            {
                lock (component.JobIds)
                {
                    component.JobIds.Add(jobID);
                }
            }
            return component;
        }

        #endregion

        #region TabExplorer

        #region  TabExplorer -> SelectedFilter

        #region TabExplorer -> SelectedFilter -> Primary Navigation

        #region TabExplorer -> SelectedFilter-> BSO -> ACProperty
        public override IAccessNav AccessNav { get { return AccessPrimary; } }
        /// <summary>
        /// The _ access primary
        /// </summary>
        ACAccessNav<TandTv3FilterTracking> _AccessPrimary;
        /// <summary>
        /// Gets the access primary.
        /// </summary>
        /// <value>The access primary.</value>
        [ACPropertyAccessPrimary(9999, TandTv3FilterTracking.ClassName, Description = "Primary navigation access over the saved tracking filters (TandTv3FilterTracking).")]
        public ACAccessNav<TandTv3FilterTracking> AccessPrimary
        {
            get
            {
                if (_AccessPrimary == null && ACType != null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQueryByClass(null, PrimaryNavigationquery(), ACType.ACIdentifier);
                    if (navACQueryDefinition != null)
                    {
                        navACQueryDefinition.CheckAndReplaceColumnsIfDifferent(NavigationqueryDefaultFilter, NavigationqueryDefaultSort);
                    }
                    _AccessPrimary = navACQueryDefinition.NewAccessNav<TandTv3FilterTracking>(TandTv3FilterTracking.ClassName, this);
                    _AccessPrimary.NavSearchExecuting += _AccessPrimary_NavSearchExecuting;
                }
                return _AccessPrimary;
            }
        }

        IQueryable<TandTv3FilterTracking> _AccessPrimary_NavSearchExecuting(IQueryable<TandTv3FilterTracking> result)
        {
            IQueryable<TandTv3FilterTracking> query = result as IQueryable<TandTv3FilterTracking>;
            if (query != null)
            {
                query.Include(c => c.TandTv3MDTrackingDirection);
                query.Include(c => c.TandTv3MDTrackingStartItemType);
            }
            return result;
        }

        protected virtual List<ACFilterItem> NavigationqueryDefaultFilter
        {
            get
            {
                return new List<ACFilterItem>()
                {
                    new ACFilterItem(Global.FilterTypes.filter, "ItemSystemNo", Global.LogicalOperators.contains, Global.Operators.or, null, true, true)
                };
            }
        }

        protected virtual List<ACSortItem> NavigationqueryDefaultSort
        {
            get
            {
                return new List<ACSortItem>()
                {
                    new ACSortItem("StartTime", Global.SortDirections.descending, true)
                };
            }
        }
        #endregion

        /// <summary>
        /// job changing active
        /// </summary>

        /// <summary>
        /// Selected property for TandTv3Job
        /// </summary>
        /// <value>The selected Job</value>
        [ACPropertySelected(9999, TandTv3FilterTracking.ClassName, "en{'Tracking'}de{'Verfolgung'}", Description = "Currently selected tracking filter. Assigning a filter writes its values to the filter fields and re-executes its tracking in the background.")]
        public TandTv3FilterTracking SelectedFilter
        {
            get
            {
                if (AccessPrimary != null && AccessPrimary.Selected != null)
                    AccessPrimary.Selected.AggregateOrderData = true;
                return AccessPrimary.Selected;
            }
            set
            {
                if (AccessPrimary.Selected != value)
                {
                    if (value != null)
                        value.AggregateOrderData = true;
                    AccessPrimary.Selected = value;
                    OnPropertyChanged(nameof(SelectedFilter));
                    if (value != null && !BackgroundWorker.IsBusy && FilterSearchNo != value.ItemSystemNo)
                        _= SelectedFilter_Changed();
                }
            }
        }

        /// <summary>
        /// List property for TandTv3Job
        /// </summary>
        /// <value>The Job list</value>
        [ACPropertyList(9999, TandTv3FilterTracking.ClassName, Description = "List of saved tracking filters (TandTv3FilterTracking); result of the navigation search.")]
        public IEnumerable<TandTv3FilterTracking> FilterList
        {
            get
            {
                return AccessPrimary.NavList;
            }
        }

        public virtual async Task SelectedFilter_Changed()
        {
            WriteFilter(SelectedFilter);
            SelectedGraphAction = GraphAction.StartGraphProgress;
            BackgroundWorker.RunWorkerAsync(BGWorkerMehtod_DoSelect);
            await ShowDialogAsync(this, DesignNameProgressBar);
        }

        #endregion

        #endregion

        [ACMethodInfo(TandTv3FilterTracking.ClassName, "en{'Delete all results'}de{'Lösche alle Ergebnisse'}", 9999, false, false, true, Global.ACKinds.MSMethodPrePost, Description = "Deletes all cached tracking results after a confirmation question (calls the stored procedure udpTandTv3FilterTrackingDelete) and clears the graph.")]
        public async void DeleteAllCacheDlg()
        {
            MsgResult msgResult = await Messages.QuestionAsync(this, "Question50042");
            if (msgResult == MsgResult.Yes)
            {
                SelectedGraphAction = GraphAction.StartGraphProgress;
                BackgroundWorker.RunWorkerAsync(BGWorkerMehtod_DoDeleteCache);
                await ShowDialogAsync(this, DesignNameProgressBar);
            }
        }

        public bool IsEnabledDeleteAllCacheDlg()
        {
            return FilterList != null && FilterList.Any();
        }

        #endregion

        #region Messages

        public void SendMessage(Msg msg)
        {
            MsgList.Add(msg);
            OnPropertyChanged(nameof(MsgList));
        }

        #region Messages -> Properties

        /// <summary>
        /// The _ current MSG
        /// </summary>
        Msg _CurrentMsg;
        /// <summary>
        /// Gets or sets the current MSG.
        /// </summary>
        /// <value>The current MSG.</value>
        [ACPropertyCurrent(9999, "Message", "en{'Message'}de{'Meldung'}", Description = "Currently selected message of the message list (errors and infos of the last tracking run).")]
        public Msg CurrentMsg
        {
            get
            {
                return _CurrentMsg;
            }
            set
            {
                _CurrentMsg = value;
                OnPropertyChanged(nameof(CurrentMsg));
            }
        }

        private ObservableCollection<Msg> msgList;
        /// <summary>
        /// Gets the MSG list.
        /// </summary>
        /// <value>The MSG list.</value>
        [ACPropertyList(9999, "Message", "en{'Messagelist'}de{'Meldungsliste'}", Description = "Messages (errors, warnings, infos) of the last tracking run.")]
        public ObservableCollection<Msg> MsgList
        {
            get
            {
                if (msgList == null)
                    msgList = new ObservableCollection<Msg>();
                return msgList;
            }
        }

        #endregion

        #endregion

        #region Filter

        #region Filter -> TrackingStyle

        ACValueItem _SelectedTrackingStyle;
        [ACPropertySelected(9999, "TrackingStyle", "en{'Direction'}de{'Richtung'}", Description = "Tracking direction: Backward (which lots were used) or Forward (which lots were produced). Filter field for the next tracking.")]
        public ACValueItem SelectedTrackingStyle
        {
            get
            {
                if (_SelectedTrackingStyle == null)
                {
                    _SelectedTrackingStyle = TrackingStyleList.FirstOrDefault(x => ((short)x.Value) == (short)MDTrackingDirectionEnum.Backward);
                }
                return _SelectedTrackingStyle;
            }
            set
            {
                if (_SelectedTrackingStyle != value)
                {
                    _SelectedTrackingStyle = value;
                    OnPropertyChanged(nameof(SelectedTrackingStyle));
                }
            }
        }

        public MDTrackingDirectionEnum FilterTrackingStyle
        {
            get
            {
                return (MDTrackingDirectionEnum)(short)SelectedTrackingStyle.Value;
            }
            set
            {
                SelectedTrackingStyle = TrackingStyleList.FirstOrDefault(x => ((short)x.Value) == (short)value);
            }
        }

        private ACValueItemList _TrackingStyleList;
        [ACPropertyList(9999, "TrackingStyle", Description = "Available tracking directions (Backward/Forward) for the SelectedTrackingStyle combo box.")]
        public IEnumerable<ACValueItem> TrackingStyleList
        {
            get
            {
                if (_TrackingStyleList == null)
                {
                    _TrackingStyleList = new ACValueItemList("TrackingStyleList");
                    _TrackingStyleList.AddEntry((short)MDTrackingDirectionEnum.Backward, ConstApp.Backward);
                    _TrackingStyleList.AddEntry((short)MDTrackingDirectionEnum.Forward, ConstApp.Forward);
                }
                return _TrackingStyleList;
            }
        }

        #endregion

        #region Filter -> ItemType

        ACValueItem _SelectedItemType;
        [ACPropertySelected(9999, "ItemType", "en{'Tracing Item'}de{'Rückverfolgende Element'}", Description = "Start item type of the tracking (e.g. FacilityBooking, FacilityPreBooking). Filter field for the next tracking.")]
        public ACValueItem SelectedItemType
        {
            get
            {
                return _SelectedItemType;
            }
            set
            {
                if (_SelectedItemType != value)
                {
                    _SelectedItemType = value;
                    OnPropertyChanged(nameof(SelectedItemType));
                }
            }
        }

        public MDTrackingStartItemTypeEnum FilterItemType
        {
            get
            {
                if (SelectedItemType == null) return MDTrackingStartItemTypeEnum.FacilityBooking;
                return (MDTrackingStartItemTypeEnum)Enum.Parse(typeof(MDTrackingStartItemTypeEnum), SelectedItemType.Value.ToString());
            }
        }

        private ACValueItemList _ItemTypeList = null;
        /// <summary>
        /// Gibt eine Liste aller Enums zurück, damit die Gui
        /// damit arbeiten kann.
        /// </summary>
        [ACPropertyList(9999, "ItemType", Description = "Available start item types for the SelectedItemType combo box (from TandTv3MDTrackingStartItemType).")]
        public IEnumerable<ACValueItem> ItemTypeList
        {
            get
            {
                if (_ItemTypeList == null)
                {
                    _ItemTypeList = new ACValueItemList("ItemTypeList");
                    var query =
                        DatabaseApp
                        .TandTv3MDTrackingStartItemType
                        .GroupJoin(DatabaseApp.ACClass, it => it.TandTv3MDTrackingStartItemTypeID, acl => acl.ACIdentifier, (it, acl) => new { ID = it.TandTv3MDTrackingStartItemTypeID, Translation = acl.Select(c => c.ACCaptionTranslation).FirstOrDefault() });
                    foreach (var item in query)
                        _ItemTypeList.AddEntry(item.ID, item.Translation);
                }
                return _ItemTypeList;
            }
        }

        #endregion

        #region Filter -> Fields

        private string _FilterSearchNo;
        [ACPropertyInfo(9999, "FilterSearchNo", "en{'Number'}de{'Nummer'}", Description = "Number of the start item (e.g. booking number) to trace. Filter field for the next tracking.")]
        public string FilterSearchNo
        {
            get
            {
                return _FilterSearchNo;
            }
            set
            {
                if (_FilterSearchNo != value)
                {
                    _FilterSearchNo = value;
                    OnPropertyChanged(nameof(FilterSearchNo));
                }
            }
        }

        private DateTime? _FilterDateFrom;
        [ACPropertyInfo(9999, "FilterDateFrom", Const.From, Description = "Optional start of the period which the tracking considers.")]
        public DateTime? FilterDateFrom
        {
            get
            {
                return _FilterDateFrom;
            }
            set
            {
                if (_FilterDateFrom != value)
                {
                    _FilterDateFrom = value;
                    OnPropertyChanged(nameof(FilterDateFrom));
                }
            }
        }

        private DateTime? _FilterDateTo;
        [ACPropertyInfo(9999, "FilterDateTo", Const.To, Description = "Optional end of the period which the tracking considers.")]
        public DateTime? FilterDateTo
        {
            get
            {
                return _FilterDateTo;
            }
            set
            {
                if (_FilterDateTo != value)
                {
                    _FilterDateTo = value;
                    OnPropertyChanged(nameof(FilterDateTo));
                }
            }
        }

        private bool _FilterRecalcAgain;
        [ACPropertyInfo(9999, "FilterRecalcAgain", "en{'Recalc'}de{'Recalc'}", Description = "If true, the tracking result is recalculated on the next run instead of being taken from the cache.")]
        public bool FilterRecalcAgain
        {
            get
            {
                return _FilterRecalcAgain;
            }
            set
            {
                if (_FilterRecalcAgain != value)
                {
                    _FilterRecalcAgain = value;
                    OnPropertyChanged(nameof(FilterRecalcAgain));
                }
            }
        }

        #endregion

        #region Filter -> DisplayType

        private ACValueItemList _DisplayTypeTitle = null;
        public IEnumerable<ACValueItem> DisplayTypeTitle
        {
            get
            {
                if (_DisplayTypeTitle == null)
                {
                    _DisplayTypeTitle = new ACValueItemList("DisplayTypeTitle");
                    _DisplayTypeTitle.AddEntry(TandTv3.Model.DisplayGroupEnum.Storage, "en{'Storage places and container'}de{'Lagerplätze und Behältnisse'}");
                    // _DisplayTypeTitle.AddEntry(DisplayGroupEnum.Quants, "en{'Facilitycharge'}de{'Chargenplatz'}");
                    // _DisplayTypeTitle.AddEntry(DisplayGroupEnum.Lots, "en{'Lot'}de{'Los'}");
                    _DisplayTypeTitle.AddEntry(TandTv3.Model.DisplayGroupEnum.Orders, "en{'Receival/Issue/Production'}de{'Eingang/Ausgang/Produktion'}");
                    // _DisplayTypeTitle.AddEntry(DisplayGroupEnum.Bookings, @"en{'Stock movement /of quantum'}de{'Lagerbewegung /Quant'}");
                    _DisplayTypeTitle.AddEntry(TandTv3.Model.DisplayGroupEnum.Machines, "en{'Machines and work centers'}de{'Maschinen und Arbeitsplätze'}");
                    _DisplayTypeTitle.AddEntry(TandTv3.Model.DisplayGroupEnum.MixPointGroup, "en{'Compressed view'}de{'Komprimierte Darstellung'}");
                    _DisplayTypeTitle.AddEntry(TandTv3.Model.DisplayGroupEnum.MixPoint, "en{'Detail view'}de{'Einzeldarstellung'}");
                    _DisplayTypeTitle.AddEntry(TandTv3.Model.DisplayGroupEnum.Material, "en{'Used and manufactured'}de{'Eingesetzt und Hergestellt'}");
                }
                return _DisplayTypeTitle;
            }
        }

        private ACValueItemList _DisplayTypeSubTitle = null;
        public IEnumerable<ACValueItem> DisplayTypeSubTitle
        {
            get
            {
                if (_DisplayTypeSubTitle == null)
                {
                    _DisplayTypeSubTitle = new ACValueItemList("DisplayTypeSubTitle");
                    _DisplayTypeSubTitle.AddEntry(TandTv3.Model.DisplayGroupEnum.Storage, "en{'Warehouse'}de{'Lager'}");
                    // _DisplayTypeSubTitle.AddEntry(DisplayGroupEnum.Quants, "en{'Quants'}de{'Quanten'}");
                    // _DisplayTypeSubTitle.AddEntry(DisplayGroupEnum.Lots, "en{'Lots'}de{'Lots'}");
                    _DisplayTypeSubTitle.AddEntry(TandTv3.Model.DisplayGroupEnum.Orders, "en{'Orders'}de{'Aufträge'}");
                    //_DisplayTypeSubTitle.AddEntry(DisplayGroupEnum.Bookings, "en{'Bookings'}de{'Buchungen'}");
                    _DisplayTypeSubTitle.AddEntry(TandTv3.Model.DisplayGroupEnum.Machines, "en{'Machines'}de{'Maschinen'}");
                    _DisplayTypeSubTitle.AddEntry(TandTv3.Model.DisplayGroupEnum.MixPointGroup, "en{'Lot/Batch'}de{'Los/Charge'}");
                    _DisplayTypeSubTitle.AddEntry(TandTv3.Model.DisplayGroupEnum.MixPoint, "en{'Lots/Batches'}de{'Lose/Chargen'}");
                    _DisplayTypeSubTitle.AddEntry(TandTv3.Model.DisplayGroupEnum.Material, "en{'Materials'}de{'Materialien'}");
                }
                return _DisplayTypeSubTitle;
            }
        }

        private TrackingDisplayItemType _SelectedDisplayType;
        [ACPropertySelected(9999, "DisplayType", "en{'DisplayType'}de{'Darstellungsart'}", Description = "Currently selected display group whose inclusion in the graph is toggled with SwitchDisplayType().")]
        public TrackingDisplayItemType SelectedDisplayType
        {
            get
            {
                return _SelectedDisplayType;
            }
            set
            {
                if (_SelectedDisplayType != value)
                {
                    _SelectedDisplayType = value;
                    OnPropertyChanged(nameof(SelectedDisplayType));
                }
            }
        }

        private List<TrackingDisplayItemType> _DisplayTypeList;
        [ACPropertyList(9999, "DisplayType", Description = "Display groups of the tracking graph (storage places, receival/issue/production, machines, compressed/detail view, materials) with their inclusion flag.")]
        public List<TrackingDisplayItemType> DisplayTypeList
        {
            get
            {
                if (_DisplayTypeList == null)
                    _DisplayTypeList = LoadDisplayTypeList();
                return _DisplayTypeList;
            }
        }

        private List<TrackingDisplayItemType> LoadDisplayTypeList()
        {
            List<TrackingDisplayItemType> result = new List<TrackingDisplayItemType>();
            result = DisplayTypeTitle
                .Join(DisplayTypeSubTitle, st => st.Value, tit => tit.Value, (st, tit) => new { Title = tit, SubTitle = st })
                .Select(c =>
                new TrackingDisplayItemType()
                {
                    Title = c.Title.ACCaption,
                    SubTitle = c.SubTitle.ACCaption,
                    IsIncluded = new List<TandTv3.Model.DisplayGroupEnum>()
                        {
                            TandTv3.Model.DisplayGroupEnum.MixPointGroup,
                            TandTv3.Model.DisplayGroupEnum.Storage
                        }.Contains((TandTv3.Model.DisplayGroupEnum)c.Title.Value),
                    ItemType = (TandTv3.Model.DisplayGroupEnum)c.Title.Value
                })
                .ToList();
            return result;
        }

        [ACMethodInfo("SwitchDisplayType", "en{'Calculate and update'}de{'Berechnen und Aktualisieren'}", 9999, false, Description = "Toggles the inclusion of the selected display group in the graph and applies the mutual exclusion rules between the display groups.")]
        public void SwitchDisplayType()
        {
            if (!IsEnabledSwitchDisplayType()) return;
            SelectedDisplayType.IsIncluded = !SelectedDisplayType.IsIncluded;
            if (SelectedDisplayType.ItemType == TandTv3.Model.DisplayGroupEnum.Material && SelectedDisplayType.IsIncluded)
            {
                DisplayTypeList.Where(c => c.ItemType == TandTv3.Model.DisplayGroupEnum.MixPoint).ToList().ForEach(x => x.IsIncluded = false);
                DisplayTypeList.Where(c => c.ItemType == TandTv3.Model.DisplayGroupEnum.MixPointGroup).ToList().ForEach(x => x.IsIncluded = false);
                DisplayTypeList.Where(c => c.ItemType == TandTv3.Model.DisplayGroupEnum.Storage).ToList().ForEach(x => x.IsIncluded = false);
            }
            else
            {
                bool mixPointIncluded = SelectedDisplayType.ItemType == TandTv3.Model.DisplayGroupEnum.MixPoint && SelectedDisplayType.IsIncluded;
                bool mixPointGroupIncluded = SelectedDisplayType.ItemType == TandTv3.Model.DisplayGroupEnum.MixPointGroup && SelectedDisplayType.IsIncluded;
                if (mixPointIncluded || mixPointGroupIncluded)
                {
                    DisplayTypeList.Where(c => c.ItemType == TandTv3.Model.DisplayGroupEnum.MixPoint).ToList().ForEach(x => x.IsIncluded = mixPointIncluded);
                    DisplayTypeList.Where(c => c.ItemType == TandTv3.Model.DisplayGroupEnum.MixPointGroup).ToList().ForEach(x => x.IsIncluded = mixPointGroupIncluded);
                }
            }
        }

        public bool IsEnabledSwitchDisplayType()
        {
            return SelectedDisplayType != null;
        }

        public List<TandTv3.Model.DisplayGroupEnum> IncludedGraphItems
        {
            get
            {
                return DisplayTypeList.Where(c => c.IsIncluded).Select(c => c.ItemType).ToList();
            }
        }

        /// <summary>
        /// Temp list for check is changed graph item
        /// </summary>
        public List<TandTv3.Model.DisplayGroupEnum> SavedIncludedDisplayTypeList { get; set; }


        public bool UseGroupResult
        {
            get
            {
                return DisplayTypeList.Where(c => c.IsIncluded).Select(c => c.ItemType).Contains(TandTv3.Model.DisplayGroupEnum.MixPointGroup);
            }
        }

        #endregion

        #region Filter -> Methods
        /// <summary>
        /// Saves this instance.
        /// </summary>
        [ACMethodCommand(TandTv3FilterTracking.ClassName, "en{'Save'}de{'Speichern'}", (short)MISort.Save, false, Global.ACKinds.MSMethodPrePost, Description = "Saves changes of the current tracking filter record (TandTv3FilterTracking).")]
        public async Task Save()
        {
            await OnSave();
        }

        public bool IsEnabledSave()
        {
            return OnIsEnabledSave();
        }

        [ACMethodInfo(TandTv3FilterTracking.ClassName, "en{'Filter'}de{'Filter'}", 9999, false, false, true, Global.ACKinds.MSMethodPrePost, Description = "Recalculates and redraws the graph with the currently included display groups (after changing DisplayTypeList).")]
        public virtual void Filter()
        {
            if (!IsEnabledFilter()) return;
            SelectedGraphAction = GraphAction.StartGraphProgress;
            BackgroundWorker.RunWorkerAsync(BGWorkerMehtod_DoRewrawGraph);
            //ShowWindow(this, DesignNameProgress1Bar, false,
            //  Global.VBDesignContainer.DockableWindow,
            //  Global.VBDesignDockState.FloatingWindow,
            //  Global.VBDesignDockPosition.Right);
        }

        public virtual bool IsEnabledFilter()
        {
            return !BackgroundWorker.IsBusy && Result != null &&
                Result.Success &&
                Result.MixPoints.Any() &&
                (
                    IncludedGraphItems.Except(SavedIncludedDisplayTypeList).Any() ||
                    SavedIncludedDisplayTypeList.Except(IncludedGraphItems).Any()
                );
        }

        [ACMethodInfo(TandTv3FilterTracking.ClassName, "en{'Search'}de{'Suchen'}", 9999, false, false, true, Global.ACKinds.MSMethodPrePost, Description = "Refreshes the list of saved trackings and re-executes the tracking of the current filter.")]
        public virtual async Task Search()
        {
            if (!IsEnabledSearch()) return;
            AccessPrimary.NavSearch();
            SelectedGraphAction = GraphAction.StartGraphProgress;
            BackgroundWorker.RunWorkerAsync(BGWorkerMehtod_DoSearch);
            await ShowDialogAsync(this, DesignNameProgressBar);
        }
        public bool IsEnabledSearch()
        {
            return !BackgroundWorker.IsBusy && !string.IsNullOrEmpty(FilterSearchNo);
        }


        [ACMethodInfo(TandTv3FilterTracking.ClassName, "en{'Start tracking'}de{'Chargenverfolgung starten'}", 9999, false, false, true, Global.ACKinds.MSMethodPrePost, Description = "Starts a new tracking: creates a TandTv3FilterTracking from the filter fields (SelectedItemType, FilterSearchNo, SelectedTrackingStyle, FilterDateFrom/To, FilterRecalcAgain) and executes it via the TandTv3Manager.")]
        public virtual async Task SearchFilter()
        {
            if (!IsEnabledSearchFilter()) return;
            SelectedFilter = ReadFilter();
            SelectedGraphAction = GraphAction.StartGraphProgress;
            BackgroundWorker.RunWorkerAsync(BGWorkerMehtod_DoSearch);
            await ShowDialogAsync(this, DesignNameProgressBar);
        }
        public bool IsEnabledSearchFilter()
        {
            return !BackgroundWorker.IsBusy && !string.IsNullOrEmpty(FilterSearchNo);
        }

        [ACMethodInteraction(Partslist.ClassName, "en{'Load'}de{'Laden'}", (short)MISort.Load, false, "SelectedPartslist", Global.ACKinds.MSMethodPrePost, Description = "Repeats the last tracking with recalculation (sets FilterRecalcAgain = true and starts a new tracking from the current filter fields).")]
        public async Task Load(bool requery = false)
        {
            if (!IsEnabledLoad()) return;
            FilterRecalcAgain = true;
            SelectedFilter = ReadFilter();
            SelectedGraphAction = GraphAction.StartGraphProgress;
            BackgroundWorker.RunWorkerAsync(BGWorkerMehtod_DoSearch);
            await ShowDialogAsync(this, DesignNameProgressBar);
        }

        public bool IsEnabledLoad()
        {
            return !BackgroundWorker.IsBusy && !string.IsNullOrEmpty(FilterSearchNo);
        }


        /// <summary>
        /// Deletes this instance.
        /// </summary>
        [ACMethodInteraction(TandTv3FilterTracking.ClassName, Const.Delete, (short)MISort.Delete, true, "SelectedFilter", Global.ACKinds.MSMethodPrePost, Description = "Deletes the result of the selected tracking (TandTv3Manager.DoDeleteTracking) and shows the next tracking afterwards.")]
        public async Task Delete()
        {
            if (!IsEnabledDelete()) return;
            SelectedGraphAction = GraphAction.StartGraphProgress;
            BackgroundWorker.RunWorkerAsync(BGWorkerMehtod_DoDelete);
            await ShowDialogAsync(this, DesignNameProgressBar);
        }

        public bool IsEnabledDelete()
        {
            return SelectedFilter != null;
        }

        public void WriteFilter(TandTv3FilterTracking filter)
        {
            if (filter != null)
            {
                SelectedItemType = ItemTypeList.FirstOrDefault(c => c.Value.ToString() == filter.TandTv3MDTrackingStartItemTypeID.ToString());
                FilterSearchNo = filter.ItemSystemNo;
                SelectedTrackingStyle = TrackingStyleList.FirstOrDefault(c => ((MDTrackingDirectionEnum)Enum.Parse(typeof(MDTrackingDirectionEnum), c.Value.ToString())) == filter.MDTrackingDirectionEnum);
                FilterDateFrom = filter.FilterDateFrom;
                FilterDateTo = filter.FilterDateTo;
            }
            else
            {
                SelectedItemType = null;
                FilterSearchNo = null;
                SelectedTrackingStyle = null;
                FilterDateFrom = null;
                FilterDateTo = null;
            }
        }

        public List<MDTrackingStartItemTypeEnum> GetIncludedItemTypes()
        {
            List<MDTrackingStartItemTypeEnum> displayTypesForPrevew = new List<MDTrackingStartItemTypeEnum>();
            foreach (var item in DisplayTypeList)
            {
                if (item.IsIncluded)
                    displayTypesForPrevew.AddRange(TandTv3.CastDisplayGroupToItemTypeEnum.Cast(item.ItemType));
            }
            return displayTypesForPrevew;
        }

        private TandTv3FilterTracking ReadFilter()
        {
            TandTv3FilterTracking filter = new TandTv3FilterTracking();
            filter.MDTrackingStartItemTypeEnum = FilterItemType;
            switch (FilterItemType)
            {
                case MDTrackingStartItemTypeEnum.FacilityBooking:
                    FacilityBooking fb = DatabaseApp.FacilityBooking.FirstOrDefault(c => c.FacilityBookingNo == FilterSearchNo);
                    if (fb != null)
                    {
                        filter.ItemSystemNo = fb.FacilityBookingNo;
                        filter.PrimaryKeyID = fb.FacilityBookingID;
                    }
                    break;
                case MDTrackingStartItemTypeEnum.FacilityPreBooking:
                    FacilityPreBooking fbPre = DatabaseApp.FacilityPreBooking.FirstOrDefault(c => c.FacilityPreBookingNo == FilterSearchNo);
                    if (fbPre != null)
                    {
                        filter.ItemSystemNo = fbPre.FacilityPreBookingNo;
                        filter.PrimaryKeyID = fbPre.FacilityPreBookingID;
                    }
                    break;
                case MDTrackingStartItemTypeEnum.InOrderPosPreview:
                    break;
                case MDTrackingStartItemTypeEnum.OutOrderPosPreview:
                    break;
                case MDTrackingStartItemTypeEnum.DeliveryNotePos:
                    break;
                default:
                    break;
            }
            filter.MDTrackingDirectionEnum = FilterTrackingStyle;
            filter.FilterDateFrom = FilterDateFrom;
            filter.FilterDateTo = FilterDateTo;
            filter.RecalcAgain = FilterRecalcAgain;
            return filter;
        }

        private void WriteNavFilter(ACQueryDefinition navACQueryDefinition, TandTv3FilterTracking filter)
        {
            navACQueryDefinition.FactoryACFilterItem("ItemTypeID", filter != null ? filter.TandTv3MDTrackingStartItemTypeID : "");
            navACQueryDefinition.FactoryACFilterItem("ItemSystemNo", filter != null ? filter.ItemSystemNo : "");
            navACQueryDefinition.FactoryACFilterItem("TrackingStyleID", filter != null ? filter.TandTv3MDTrackingDirectionID : "");

            navACQueryDefinition.FactoryACFilterItem("FilterDateFrom", (filter != null && filter.FilterDateFrom != null) ? filter.FilterDateFrom.ToString() : "");
            navACQueryDefinition.FactoryACFilterItem("FilterDateTo", (filter != null && filter.FilterDateTo != null) ? filter.FilterDateTo.ToString() : "");
        }

        #endregion

        #endregion

        #region TabData

        #region TabData -> SelectedDeliveryNote


        private DeliveryNotePosPreview _SelectedDeliveryNote;
        /// <summary>
        /// Selected property for DeliveryNote
        /// </summary>
        /// <value>The selected DeliveryNote</value>
        [ACPropertySelected(9999, "DeliveryNote", "en{'Delivery note'}de{'Lieferschein'}", Description = "Currently selected delivery note position of the tracking result (TabData).")]
        public DeliveryNotePosPreview SelectedDeliveryNote
        {
            get
            {
                return _SelectedDeliveryNote;
            }
            set
            {
                if (_SelectedDeliveryNote != value)
                {
                    _SelectedDeliveryNote = value;
                    OnPropertyChanged(nameof(SelectedDeliveryNote));
                }
            }
        }


        /// <summary>
        /// List property for DeliveryNote
        /// </summary>
        /// <value>The DeliveryNote list</value>
        [ACPropertyList(9999, "DeliveryNote", Description = "Delivery note positions of the current tracking result (Result.DeliveryNotes).")]
        public List<DeliveryNotePosPreview> DeliveryNoteList
        {
            get
            {
                if (Result == null) return null;
                return Result.DeliveryNotes;
            }
        }

        #endregion

        #region TabData -> SelectedFacilityCharge

        private FacilityChargeModel _SelectedFacilityCharge;
        /// <summary>
        /// Selected property for FacilityCharge
        /// </summary>
        /// <value>The selected FacilityCharge</value>
        [ACPropertySelected(9999, "FacilityCharge", "en{'Facility charge'}de{'Charge'}", Description = "Currently selected facility charge (lot/quant) of the tracking result (TabData).")]
        public FacilityChargeModel SelectedFacilityCharge
        {
            get
            {
                return _SelectedFacilityCharge;
            }
            set
            {
                if (_SelectedFacilityCharge != value)
                {
                    _SelectedFacilityCharge = value;
                    OnPropertyChanged(nameof(SelectedFacilityCharge));
                }
            }
        }

        /// <summary>
        /// List property for FacilityCharge
        /// </summary>
        /// <value>The FacilityCharge list</value>
        [ACPropertyList(9999, "FacilityCharge", Description = "Facility charges (lots/quants) of the current tracking result (Result.FacilityCharges).")]
        public List<FacilityChargeModel> FacilityChargeList
        {
            get
            {
                if (Result == null) return null;
                return Result.FacilityCharges;
            }
        }

        #endregion

        #region TabData -> TandTMixPoint

        private TandTv3Point _SelectedTandTMixPoint;
        /// <summary>
        /// Selected property for TandTv3StepItem
        /// </summary>
        /// <value>The selected StepItem</value>
        [ACPropertySelected(9999, "TandTMixPoint", "en{'Lot formation'}de{'Losbildung'}", Description = "Currently selected mix point (lot formation step) of the tracking result; determines the lab order lists.")]
        public TandTv3Point SelectedTandTMixPoint
        {
            get
            {
                return _SelectedTandTMixPoint;
            }
            set
            {
                if (_SelectedTandTMixPoint != value)
                {
                    _SelectedTandTMixPoint = value;
                    if (SelectedTandTMixPoint != null)
                        if (SelectedTandTMixPoint.ExistLabOrder)
                            SelectedACObjectWithLabOrder = SelectedTandTMixPoint.ItemsWithLabOrder.FirstOrDefault();
                    OnPropertyChanged(nameof(SelectedTandTMixPoint));
                    OnPropertyChanged(nameof(ACObjectWithLabOrderList));
                }
            }
        }

        /// <summary>
        /// List property for TandTv3StepItem
        /// </summary>
        /// <value>The StepItem list</value>
        [ACPropertyList(9999, "TandTMixPoint", Description = "Mix points (lot formation steps) of the current tracking result (Result.MixPoints).")]
        public List<TandTv3Point> TandTMixPointList
        {
            get
            {
                if (Result == null) return null;
                return Result.MixPoints;
            }
        }

        #endregion

        #endregion

        #region Graphic route preview
        private List<List<TandTPath>> _AvailableTandTEdges;
        [ACPropertyInfo(999, Description = "Graph edges of the current tracking result, grouped as paths for the graph control.")]
        public List<List<TandTPath>> AvailableTandTEdges
        {
            get
            {
                return _AvailableTandTEdges;
            }
            set
            {
                _AvailableTandTEdges = value;
                OnPropertyChanged(nameof(AvailableTandTEdges));
            }
        }

        public IACObject SelectedTandTPointPresenter
        {
            get;
            set;
        }

        private List<IACObject> _ActiveTandTObjects;
        [ACPropertyInfo(999, Description = "Graph nodes currently highlighted/activated in the selection manager.")]
        public List<IACObject> ActiveTandTObjects
        {
            get { return _ActiveTandTObjects; }
            set
            {
                _ActiveTandTObjects = value;
                OnPropertyChanged(nameof(ActiveTandTObjects));
            }
        }

        private List<IACObject> _ActiveTandTPaths;
        [ACPropertyInfo(999, Description = "Graph edges (paths) currently highlighted/activated in the selection manager.")]
        public List<IACObject> ActiveTandTPaths
        {
            get { return _ActiveTandTPaths; }
            set
            {
                _ActiveTandTPaths = value;
                OnPropertyChanged(nameof(ActiveTandTPaths));
            }
        }

        [ACMethodInfo("", "en{'Show details'}de{'Details anzeigen'}", 999, Description = "Opens the detail dialog of the given graph node (TandTPointPresenter).")]
        public async Task ShowDetails(TandTPointPresenter pointPresenter)
        {
            GraphItem = pointPresenter.Content;
            string designName = pointPresenter.Content.GetType().Name + "_ControlDialog";
            await ShowDialogAsync(this, designName);
        }

        private bool _UseEdgesRouting = false;
        [ACPropertyInfo(999, "", "en{'Crossing avoidance'}de{'Kreuzungen minimieren'}", Description = "If true, the graph edge routing tries to minimize edge crossings.")]
        public bool UseEdgesRouting
        {
            get => _UseEdgesRouting;
            set
            {
                _UseEdgesRouting = value;
                OnPropertyChanged(nameof(UseEdgesRouting));
            }
        }

        [ACMethodInfo("", "en{'Recalc. edges'}de{'Kanten neu berech.'}", 999, Description = "Recalculates the edge routing of the tracking graph.")]
        public void RecalcEdgesRoute()
        {
            SelectedGraphAction = GraphAction.None;
            SelectedGraphAction = GraphAction.RecalcEdgesRoute;
        }

        #endregion

        #region TabLabOrder

        #region TabLabOrder -> ACObjectWithLabOrder

        #region ACObjectWithLabOrder
        private MixPointLabOrder _SelectedACObjectWithLabOrder;
        /// <summary>
        /// Selected property for IACObject
        /// </summary>
        /// <value>The selected ACObjectWithLabOrder</value>
        [ACPropertySelected(9999, "ACObjectWithLabOrder", "en{'Material with lab report'}de{'Material mit Laborbericht'}", Description = "Currently selected item of the selected mix point which has lab orders attached.")]
        public MixPointLabOrder SelectedACObjectWithLabOrder
        {
            get
            {
                return _SelectedACObjectWithLabOrder;
            }
            set
            {
                if (_SelectedACObjectWithLabOrder != value)
                {
                    _SelectedACObjectWithLabOrder = value;
                    if (SelectedACObjectWithLabOrder != null)
                        SelectedLabOrder = SelectedACObjectWithLabOrder.LabOrderWithItems.Keys.FirstOrDefault();
                    OnPropertyChanged(nameof(SelectedACObjectWithLabOrder));
                    OnPropertyChanged(nameof(LabOrderList));
                }
            }
        }

        /// <summary>
        /// List property for IACObject
        /// </summary>
        /// <value>The ACObjectWithLabOrder list</value>
        [ACPropertyList(9999, "ACObjectWithLabOrder", Description = "Items of the selected mix point which have lab orders attached.")]
        public List<MixPointLabOrder> ACObjectWithLabOrderList
        {
            get
            {
                if (SelectedTandTMixPoint == null) return null;
                return _SelectedTandTMixPoint.ItemsWithLabOrder;
            }
        }

        #endregion

        #endregion

        #region TabLabOrder -> LabOrder

        private LabOrder _SelectedLabOrder;
        /// <summary>
        /// Selected property for LabOrder
        /// </summary>
        /// <value>The selected LabOrder</value>
        [ACPropertySelected(9999, "LabOrder", "en{'Lab report'}de{'Laborbericht'}", Description = "Currently selected lab order of the selected item with lab report.")]
        public LabOrder SelectedLabOrder
        {
            get
            {
                return _SelectedLabOrder;
            }
            set
            {
                if (_SelectedLabOrder != value)
                {
                    _SelectedLabOrder = value;
                    if (SelectedLabOrder != null &&
                        SelectedACObjectWithLabOrder != null &&
                        SelectedACObjectWithLabOrder.LabOrderWithItems != null &&
                        SelectedACObjectWithLabOrder.LabOrderWithItems.Values.FirstOrDefault() != null)
                        SelectedLabOrderPos = SelectedACObjectWithLabOrder.LabOrderWithItems.Values.FirstOrDefault().FirstOrDefault();
                    OnPropertyChanged(nameof(SelectedLabOrder));
                    OnPropertyChanged(nameof(LabOrderPosList));
                }
            }
        }

        /// <summary>
        /// List property for LabOrder
        /// </summary>
        /// <value>The LabOrder list</value>
        [ACPropertyList(9999, "LabOrder", Description = "Lab orders of the selected item with lab report.")]
        public List<LabOrder> LabOrderList
        {
            get
            {
                if (SelectedTandTMixPoint == null || SelectedACObjectWithLabOrder == null) return null;
                return
                    SelectedTandTMixPoint
                    .ItemsWithLabOrder
                    .Where(c => c.ID == SelectedACObjectWithLabOrder.ID)
                    .SelectMany(c => c.LabOrderWithItems.Keys)
                    .ToList();
            }
        }

        [ACMethodInteraction("DeliveryNoteTypeList", "en{'Show LabOrder'}de{'Zeige Laborauftrag'}", 50, false, Description = "Selects the tracking mix point and the item with lab order that belongs to the selected delivery note position, so the lab orders and results are shown in the laboratory tab.")]
        public virtual void ShowLaborInfoForDn()
        {
            if (!IsEnabledShowLaborInfoForDn() || Result == null)
                return;

            Guid deliveryNotePosID = SelectedDeliveryNote.DeliveryNotePosID;
            DeliveryNotePos deliveryNotePos = DatabaseApp.DeliveryNotePos.FirstOrDefault(c => c.DeliveryNotePosID == deliveryNotePosID);
            if (deliveryNotePos == null || !deliveryNotePos.InOrderPosID.HasValue)
                return;

            Guid inOrderPosID = deliveryNotePos.InOrderPosID.Value;
            TandTv3Point mixPoint = Result.MixPoints.FirstOrDefault(c => c.ItemsWithLabOrder.Any(i => i.ID == inOrderPosID));
            if (mixPoint == null)
                return;

            SelectedTandTMixPoint = mixPoint;
            MixPointLabOrder labOrderItem = mixPoint.ItemsWithLabOrder.FirstOrDefault(i => i.ID == inOrderPosID);
            if (labOrderItem != null)
                SelectedACObjectWithLabOrder = labOrderItem;
        }

        public bool IsEnabledShowLaborInfoForDn()
        {
            return SelectedDeliveryNote != null;
        }

        #endregion

        #region TabLabOrder -> LabOrderPos

        private LabOrderPos _SelectedLabOrderPos;
        /// <summary>
        /// Selected property for LabOrderPos
        /// </summary>
        /// <value>The selected LabOrderPos</value>
        [ACPropertySelected(9999, "LabOrderPos", "en{'Laboratory order line'}de{'Laborauftrag Position'}", Description = "Currently selected lab order position of the selected lab order.")]
        public LabOrderPos SelectedLabOrderPos
        {
            get
            {
                return _SelectedLabOrderPos;
            }
            set
            {
                if (_SelectedLabOrderPos != value)
                {
                    _SelectedLabOrderPos = value;
                    OnPropertyChanged(nameof(SelectedLabOrderPos));
                }
            }
        }

        /// <summary>
        /// List property for LabOrderPos
        /// </summary>
        /// <value>The LabOrderPos list</value>
        [ACPropertyList(9999, "LabOrderPos", Description = "Lab order positions of the selected lab order.")]
        public List<LabOrderPos> LabOrderPosList
        {
            get
            {
                if (SelectedTandTMixPoint == null || SelectedACObjectWithLabOrder == null || SelectedLabOrder == null) return null;
                return
                    SelectedTandTMixPoint
                    .ItemsWithLabOrder
                    .Where(c => c.ID == SelectedACObjectWithLabOrder.ID)
                    .SelectMany(c => c.LabOrderWithItems)
                    .Where(c => c.Key.LabOrderID == SelectedLabOrder.LabOrderID)
                    .SelectMany(c => c.Value)
                    .ToList();
            }
        }

        #endregion

        #endregion

        #region BackgroundWorker

        #region BackgroundWorker 

        /// <summary>
        /// </summary>
        /// <param name="sender">The sender.</param>
        /// <param name="e">The <see cref="DoWorkEventArgs"/> instance containing the event data.</param>
        public override void BgWorkerDoWork(object sender, DoWorkEventArgs e)
        {
            base.BgWorkerDoWork(sender, e);
            ACBackgroundWorker worker = sender as ACBackgroundWorker;
            string command = e.Argument.ToString();
            switch (command)
            {
                case BGWorkerMehtod_DoSearch:
                    e.Result = DoSearchAsync(worker, e);
                    break;
                case BGWorkerMehtod_DoSelect:
                    e.Result = DoSelectAsync(worker, e);
                    break;
                case BGWorkerMehtod_DoDelete:
                    e.Result = DoDeleteAsync(worker, e);
                    break;
                case BGWorkerMehtod_DoDeleteCache:
                    e.Result = DoDeleteCacheAsync(worker, e);
                    break;
                case BGWorkerMehtod_DoRewrawGraph:
                    e.Result = DoRewrawGraph(worker, e);
                    break;
            }
        }

        public override void BgWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            base.BgWorkerCompleted(sender, e);
            CloseWindow(this, DesignNameProgressBar);
            ACBackgroundWorker worker = sender as ACBackgroundWorker;
            string command = worker.EventArgs.Argument.ToString();

            if (e.Cancelled)
            {
                SendMessage(new Msg() { MessageLevel = eMsgLevel.Info, Message = string.Format(@"Operation {0} canceled by user!", command) });
            }
            if (e.Error != null)
            {
                SendMessage(new Msg() { MessageLevel = eMsgLevel.Error, Message = string.Format(@"Error by doing {0}! Message:{1}", command, e.Error.Message) });
            }
            else
            {
                switch (command)
                {
                    case BGWorkerMehtod_DoSearch:
                        DoSearchFinish(e.Result as TandTv3.TandTResult);
                        break;
                    case BGWorkerMehtod_DoSelect:
                        DoSearchFinish(e.Result as TandTv3.TandTResult);
                        break;
                    case BGWorkerMehtod_DoDelete:
                        KeyValuePair<TandTv3.TandTResult, MsgWithDetails> deleteResult = new KeyValuePair<TandTv3.TandTResult, MsgWithDetails>();
                        if (e.Result != null)
                        {
                            deleteResult = (KeyValuePair<TandTv3.TandTResult, MsgWithDetails>)e.Result;
                            DoDeleteFinish(deleteResult);
                        }
                        break;
                    case BGWorkerMehtod_DoDeleteCache:
                        bool isDeleteCacheSuccess = (bool)e.Result;
                        if (isDeleteCacheSuccess)
                            DoDeleteChacheFinish();
                        break;
                    case BGWorkerMehtod_DoRewrawGraph:
                        TandTGraphModel graphModel = (TandTGraphModel)e.Result;
                        DoRedrawGraph(graphModel);
                        break;
                }
            }
        }
        #endregion

        #region BackgroundWorker -> BGWorker mehtods -> Methods for call

        public TandTv3.TandTResult DoSearchAsync(ACBackgroundWorker worker, DoWorkEventArgs e)
        {
            SelectedFilter.BackgroundWorker = worker;
            SelectedFilter.DoWorkEventArgs = e;
            TandTv3.TandTResult result = TandTv3Manager.DoTracking(DatabaseApp, SelectedFilter, Root.Environment.User.Initials, UseGroupResult);
            return result;
        }

        public TandTv3.TandTResult DoSelectAsync(ACBackgroundWorker worker, DoWorkEventArgs e)
        {
            if (SelectedFilter == null) return null;
            SelectedFilter.BackgroundWorker = worker;
            SelectedFilter.DoWorkEventArgs = e;
            TandTv3.TandTResult result = TandTv3Manager.DoSelect(DatabaseApp, SelectedFilter, Root.Environment.User.Initials, UseGroupResult);
            return result;
        }

        public virtual KeyValuePair<TandTv3.TandTResult, MsgWithDetails> DoDeleteAsync(ACBackgroundWorker worker, DoWorkEventArgs e)
        {
            SelectedFilter.BackgroundWorker = worker;
            SelectedFilter.DoWorkEventArgs = e;
            MsgWithDetails msg = TandTv3Manager.DoDeleteTracking(DatabaseApp, SelectedFilter);
            TandTv3FilterTracking nextFilter = FilterList.FirstOrDefault(c => c.TandTv3FilterTrackingID != SelectedFilter.TandTv3FilterTrackingID);
            TandTv3.TandTResult result = null;
            if (nextFilter != null)
                result = TandTv3Manager.DoSelect(DatabaseApp, nextFilter, Root.Environment.User.Initials, UseGroupResult);
            else
                result = new TandTv3.TandTResult(TandTv3Manager.TandTv3Command) { Success = false };
            return new KeyValuePair<TandTv3.TandTResult, MsgWithDetails>(result, msg);
        }

        public virtual bool DoDeleteCacheAsync(ACBackgroundWorker worker, DoWorkEventArgs e)
        {
            bool success = false;
            try
            {
                DatabaseApp.Database.ExecuteSql(FormattableStringFactory.Create("udpTandTv3FilterTrackingDelete @p0", new object[] { null }));
                success = true;
            }
            catch (Exception ec)
            {
                SendMessage(new Msg()
                {
                    Message = ec.Message,
                    MessageLevel = eMsgLevel.Error
                });
            }
            return success;
        }

        public virtual TandTGraphModel DoRewrawGraph(ACBackgroundWorker worker, DoWorkEventArgs e)
        {
            return GraphCommand.BuildGraphResult(Result, IncludedGraphItems, GetGraphModel());
        }

        public TandTGraphModel GetGraphModel()
        {
            return new TandTGraphModel()
            {
                AllGeneratedTandTPointPresenterComponents = AllGeneratedTandTPointPresenterComponents,
                TandTPointPresenterClass = TandTPointPresenterClass,
                DummyClass = DummyClass
            };
        }

        #endregion

        #region  BackgroundWorker -> BGWorker methods -> Callback methods (Finish / Completed)
        public virtual void DoSearchFinish(TandTv3.TandTResult result)
        {
            DoItemsClear();
            Result = result;
            if (result != null)
            {
                if (result.Success)
                {
                    TandTv3FilterTracking tmpFilterTracking = DatabaseApp.TandTv3FilterTracking.FirstOrDefault(c => c.TandTv3FilterTrackingID == result.Filter.TandTv3FilterTrackingID);
                    if (tmpFilterTracking != null)
                    {
                        WriteFilter(tmpFilterTracking);

                        if (result.Filter.RecalcAgain)
                            AccessPrimary.NavList.Remove(tmpFilterTracking);
                        bool addToList = !AccessPrimary.NavList.Any(c => c.MDTrackingDirectionEnum == tmpFilterTracking.MDTrackingDirectionEnum && c.ItemSystemNo == tmpFilterTracking.ItemSystemNo);
                        if (addToList)
                            AccessPrimary.NavList.Add(tmpFilterTracking);
                        if (result.Filter.RecalcAgain || addToList)
                        {
                            AccessPrimary.NavSearch();
                            OnPropertyChanged(nameof(FilterList));
                        }
                        SelectedFilter = tmpFilterTracking;
                        var graphModel = GraphCommand.BuildGraphResult(result, IncludedGraphItems, GetGraphModel());
                        ProcessGraph(graphModel);
                        SelectedGraphAction = GraphAction.InitGraphSurface;
                        SelectedTandTMixPoint = result.MixPoints.FirstOrDefault(c => c.ExistLabOrder);
                    }
                }
                else
                {
                    SelectedGraphAction = GraphAction.CleanUpGraph;
                }
                if (result.ErrorMsg != null)
                {
                    SendMessage(result.ErrorMsg);
                    if (result.ErrorMsg.MsgDetails != null)
                        foreach (var subMessage in result.ErrorMsg.MsgDetails)
                            SendMessage(subMessage);
                }
            }
            DoItemsOnPropertyChanged();
        }

        public virtual void DoDeleteFinish(KeyValuePair<TandTv3.TandTResult, MsgWithDetails> deleteResult)
        {
            MsgList.Add(deleteResult.Value);
            CurrentMsg = deleteResult.Value;
            if (CurrentMsg.MessageLevel == eMsgLevel.Info)
            {
                AccessPrimary.NavList.Remove(SelectedFilter);
                if (Result.Success)
                    SelectedFilter = AccessPrimary.NavList.FirstOrDefault(c => c.TandTv3FilterTrackingID == Result.Filter.TandTv3FilterTrackingID);
                else
                {
                    SelectedFilter = null;
                    Result = null;
                }
            }
            if (deleteResult.Key != null)
                DoSearchFinish(deleteResult.Key);
            else
            {
                DoModelCleanUp();
                SelectedGraphAction = GraphAction.CleanUpGraph;
            }
        }


        public virtual void DoDeleteChacheFinish()
        {
            Result = null;
            DoModelCleanUp();
            SelectedGraphAction = GraphAction.CleanUpGraph;
        }

        public virtual void DoRedrawGraph(TandTGraphModel graphModel)
        {
            ProcessGraph(graphModel);
            SelectedGraphAction = GraphAction.InitGraphSurface;
        }

        public void ProcessGraph(TandTGraphModel graphModel)
        {
            RemoveGraphJob(ActualGraphJobID);
            CleanUpGrapModel();
            if (graphModel.Success)
            {
                ActualGraphJobID = graphModel.JobID;
                TandTPath tmp = new TandTPath();
                tmp.AddRange(graphModel.GraphEdges);
                AvailableTandTEdges = new List<List<TandTPath>>() { new List<TandTPath>() { tmp } };
            }
            else if (graphModel.Error != null)
            {
                MsgList.Add(graphModel.GetDetailedMessage());
            }
            SavedIncludedDisplayTypeList = IncludedGraphItems.ToList();
        }

        public virtual void RemoveGraphJob(Guid jobID)
        {
            foreach (var item in AllGeneratedTandTPointPresenterComponents)
            {
                item.JobIds.Remove(jobID);
            }
        }

        public virtual void DoModelCleanUp()
        {
            DoItemsClear();
            DoItemsOnPropertyChanged();
            AccessNav.NavSearch();
            OnPropertyChanged(nameof(FilterList));
            CleanUpGrapModel();
        }

        public virtual void CleanUpGrapModel()
        {
            ActiveTandTObjects = new List<IACObject>();
            ActiveTandTPaths = new List<IACObject>();
            AvailableTandTEdges = null;
        }

        #endregion

        #endregion

        #region Metods -> helper methods

        public virtual void DoItemsClear()
        {
            SelectedDeliveryNote = null;
            SelectedFacilityCharge = null;
            SelectedACObjectWithLabOrder = null;
            SelectedLabOrder = null;
            SelectedLabOrderPos = null;
        }

        public virtual void DoItemsOnPropertyChanged()
        {
            OnPropertyChanged(nameof(FilterList));

            OnPropertyChanged(nameof(TandTMixPointList));

            OnPropertyChanged(nameof(DeliveryNoteList));
            OnPropertyChanged(nameof(FacilityChargeList));
            OnPropertyChanged(nameof(ACObjectWithLabOrderList));
            OnPropertyChanged(nameof(LabOrderList));
            OnPropertyChanged(nameof(LabOrderPosList));

        }

        #endregion

        #region Routing

        protected ACRef<ACComponent> _RoutingService = null;
        protected ACComponent RoutingService
        {
            get
            {
                if (_RoutingService == null)
                    return null;
                return _RoutingService.ValueT;
            }
        }

        public bool IsRoutingServiceAvailable
        {
            get
            {
                return RoutingService != null && RoutingService.ConnectionState != ACObjectConnectionState.DisConnected;
            }
        }

        public void Test()
        {
            //core.datamodel.ACClass from = DatabaseApp.ContextIPlus.ACClass.FirstOrDefault(c => c.ACURLComponentCached == @"\AppRoesterei\NachBehWa24");
            ////core.datamodel.ACClass to = DatabaseApp.ContextIPlus.ACClass.FirstOrDefault(c => c.ACURLComponentCached == @"\AppRoesterei\SiloGrp2\Silo328");
            //RoutingResult result = ACRoutingService.MemSelectRoutes(Database.ContextIPlus, @"\AppAnnahme\SiloGrp4\Silo227", @"\AppRoesterei\SiloGrp2\Silo328", RouteDirections.Forwards, "", 1, true, true, null, RoutingService);
            //var test = ACRoutingService.FindSuccessors(RoutingService, DatabaseApp.ContextIPlus, false, from, PAProcessModule.SelRuleID_ProcessModule, RouteDirections.Forwards, null,
            //                                           (c, p, r) => typeof(PAProcessModule).IsAssignableFrom(c.ObjectFullType), null, 1, true, true, false, false, 1, false);
        }

        #endregion

    }
}
