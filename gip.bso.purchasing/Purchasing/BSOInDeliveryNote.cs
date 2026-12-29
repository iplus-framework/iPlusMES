// ***********************************************************************
// Assembly         : gip.bso.purchasing
// Author           : DLisak
// Created          : 10-16-2012
//
// Last Modified By : DLisak
// Last Modified On : 10-16-2012
// ***********************************************************************
// <copyright file="BSOInDeliveryNote.cs" company="gip mbh, Oftersheim, Germany">
//     Copyright (c) gip mbh, Oftersheim, Germany. All rights reserved.
// </copyright>
// <summary></summary>
// ***********************************************************************
using gip.bso.masterdata;
using gip.core.autocomponent;
using gip.core.datamodel;
using gip.mes.autocomponent;
using gip.mes.datamodel;
using gip.mes.facility;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static gip.core.datamodel.Global;
using static gip.mes.datamodel.MDDelivNoteState;

namespace gip.bso.purchasing
{
    /// <summary>
    /// Businessobject or App for the goods receipt ("Warenannahme"): it manages purchase delivery notes (DeliveryNote of type Receipt) and their positions (DeliveryNotePos),
    /// assigns open purchase order positions (InOrderPos) to the delivery note and books the incoming material into stock (FacilityBooking via pre-bookings).
    /// To search records enter the search string in the SearchWord property. The database result is copied to the DeliveryNoteList property.
    /// Then call NavigateFirst() to set CurrentDeliveryNote with the first record in the list.
    /// CurrentDeliveryNote is used to display and edit the currently selected delivery note. Its positions are provided in DeliveryNotePosList,
    /// the selected position in SelectedDeliveryNotePos/CurrentDeliveryNotePos.
    /// Property changes should always be made to CurrentDeliveryNote and when all field values have been changed, the Save() method must be called
    /// to save the changes in the database before navigating to the next record or creating a new record.
    /// The New() method creates a new DeliveryNote of type Receipt with a new delivery note number and assigns it to CurrentDeliveryNote.
    /// The Delete() method deletes the current delivery note provided there are no foreign key relationships (e.g. posted bookings); always call Save() after Delete().
    /// The Load() method updates the CurrentDeliveryNote object with fresh database data if another user has made changes in the background.
    /// To assign an open purchase order position: select it in CurrentInOrderPos (list: InOrderPosList, filterable via FilterMaterial, FilterTransportMode,
    /// FilterDelivDateFrom/FilterDelivDateTo) and call AssignInOrderPos(). Optionally set PartialQuantity before to assign only a partial quantity.
    /// UnassignInOrderPos() removes the position currently selected in CurrentDeliveryNotePos again.
    /// Positions that originate from a picking order are assigned with AssignPicking() using CurrentInOrderPosFromPicking (list: InOrderPosFromPickingList).
    /// Goods receipt booking: for the selected position (CurrentDeliveryNotePos) call NewFacilityPreBooking() to create a pre-booking.
    /// The booking parameters are edited on CurrentACMethodBooking (InwardFacility, InwardFacilityCharge, InwardFacilityLot, InwardQuantity, ...).
    /// With ShowDlgInwardAvailableQuants() an existing stock quant can be chosen (confirm with DlgAvailableQuantsOk, abort with DlgAvailableQuantsCancel).
    /// NewFacilityLot() creates a new lot for lot-managed materials, ShowFacilityLot() shows the current lot.
    /// BookCurrentACMethodBooking() posts the current pre-booking (stock inward movement) and BookAllACMethodBookings() posts all pre-bookings of the delivery note.
    /// CancelFacilityPreBooking() creates a cancellation pre-booking, DeleteFacilityPreBooking() deletes the current pre-booking.
    /// The posted bookings of the selected position are listed in FacilityBookingList and FacilityBookingChargeList (booking history).
    /// CancelDelivery() cancels the whole delivery note: it cancels the pre-bookings, posts the cancellation bookings and sets the delivery note state
    /// to Cancelled when all assigned positions are cancelled.
    /// CompleteInDeliveryNote() finishes the delivery note (sets the state to Completed).
    /// CreateOrUpdatePicking() creates or updates a picking order from the delivery note and completes it; ShowPickingOrder() shows the assigned picking order.
    /// ShowInOrder() shows the purchase order of the selected position. CreateNewLabOrderFromInOrder() and ShowLabOrderFromInOrder() create or show
    /// a lab order for the selected position.
    /// DeliveryCompanyRating, ShipperCompanyRating and FinisherCompanyRating manage the supplier ratings of the delivery note;
    /// ShowDeliveryCompanyRatingComplaint(), ShowShipperCompanyRatingComplaint() and ShowFinisherCompanyRatingComplaint() open the rating complaint dialog.
    /// ShowDialogNewDeliveryNote(), ShowDialogNote(), ShowDialogOrder() and ShowDialogOrderInfo() are entry points for other modules to open this BSO
    /// as a dialog for a given delivery note number.
    /// Visit the https://github.com/search?q=org%3Aiplus-framework%20BSOInDeliveryNote&amp;type=code on github to read the source code and get a full understanding, or use the github MCP API and search for the class name.
    /// </summary>
    [ACClassInfo(Const.PackName_VarioPurchase, "een{'Purchase Delivery Note'}de{'Lieferschein (Einkauf)'}", Global.ACKinds.TACBSO, Global.ACStorableTypes.NotStorable, true, true, Const.QueryPrefix + DeliveryNote.ClassName,
        Description = @"Businessobject or App for the goods receipt (""Warenannahme""): it manages purchase delivery notes (DeliveryNote of type Receipt) and their positions (DeliveryNotePos), assigns open purchase order positions (InOrderPos) to the delivery note and books the incoming material into stock (FacilityBooking via pre-bookings).
        To search records enter the search string in the SearchWord property. The database result is copied to the DeliveryNoteList property.
        Then call NavigateFirst() to set CurrentDeliveryNote with the first record in the list.
        CurrentDeliveryNote is used to display and edit the currently selected delivery note. Its positions are provided in DeliveryNotePosList, the selected position in SelectedDeliveryNotePos/CurrentDeliveryNotePos.
        Property changes should always be made to CurrentDeliveryNote and when all field values have been changed, the Save() method must be called to save the changes in the database before navigating to the next record or creating a new record.
        The New() method creates a new DeliveryNote of type Receipt with a new delivery note number and assigns it to CurrentDeliveryNote.
        The Delete() method deletes the current delivery note provided there are no foreign key relationships (e.g. posted bookings); always call Save() after Delete().
        The Load() method updates the CurrentDeliveryNote object with fresh database data if another user has made changes in the background.
        To assign an open purchase order position: select it in CurrentInOrderPos (list: InOrderPosList, filterable via FilterMaterial, FilterTransportMode, FilterDelivDateFrom/FilterDelivDateTo) and call AssignInOrderPos(). Optionally set PartialQuantity before to assign only a partial quantity.
        UnassignInOrderPos() removes the position currently selected in CurrentDeliveryNotePos again.
        Positions that originate from a picking order are assigned with AssignPicking() using CurrentInOrderPosFromPicking (list: InOrderPosFromPickingList).
        Goods receipt booking: for the selected position (CurrentDeliveryNotePos) call NewFacilityPreBooking() to create a pre-booking. The booking parameters are edited on CurrentACMethodBooking (InwardFacility, InwardFacilityCharge, InwardFacilityLot, InwardQuantity, ...).
        With ShowDlgInwardAvailableQuants() an existing stock quant can be chosen (confirm with DlgAvailableQuantsOk, abort with DlgAvailableQuantsCancel). NewFacilityLot() creates a new lot for lot-managed materials, ShowFacilityLot() shows the current lot.
        BookCurrentACMethodBooking() posts the current pre-booking (stock inward movement) and BookAllACMethodBookings() posts all pre-bookings of the delivery note. CancelFacilityPreBooking() creates a cancellation pre-booking, DeleteFacilityPreBooking() deletes the current pre-booking.
        The posted bookings of the selected position are listed in FacilityBookingList and FacilityBookingChargeList (booking history).
        CancelDelivery() cancels the whole delivery note: it cancels the pre-bookings, posts the cancellation bookings and sets the delivery note state to Cancelled when all assigned positions are cancelled.
        CompleteInDeliveryNote() finishes the delivery note (sets the state to Completed).
        CreateOrUpdatePicking() creates or updates a picking order from the delivery note and completes it; ShowPickingOrder() shows the assigned picking order.
        ShowInOrder() shows the purchase order of the selected position. CreateNewLabOrderFromInOrder() and ShowLabOrderFromInOrder() create or show a lab order for the selected position.
        DeliveryCompanyRating, ShipperCompanyRating and FinisherCompanyRating manage the supplier ratings of the delivery note; ShowDeliveryCompanyRatingComplaint(), ShowShipperCompanyRatingComplaint() and ShowFinisherCompanyRatingComplaint() open the rating complaint dialog.
        ShowDialogNewDeliveryNote(), ShowDialogNote(), ShowDialogOrder() and ShowDialogOrderInfo() are entry points for other modules to open this BSO as a dialog for a given delivery note number.
        Visit the https://github.com/search?q=org%3Aiplus-framework%20BSOInDeliveryNote&type=code on github to read the source code and get a full understanding, or use the github MCP API and search for the class name.
        ")]
    [ACQueryInfo(Const.PackName_VarioPurchase, Const.QueryPrefix + "InOrderPosOpen", "en{'Open Purchase Order Pos.'}de{'Offene Bestellposition'}", typeof(InOrderPos), InOrderPos.ClassName, MDDelivPosState.ClassName + "\\MDDelivPosStateIndex", "TargetDeliveryDate,Material\\MaterialNo")]
    [ACQueryInfo(Const.PackName_VarioPurchase, Const.QueryPrefix + "BookingFacility", ConstApp.Facility, typeof(Facility), Facility.ClassName, MDFacilityType.ClassName + "\\MDFacilityTypeIndex", "FacilityNo")]
    [ACQueryInfo(Const.PackName_VarioPurchase, Const.QueryPrefix + "BookingFacilityLot", ConstApp.Lot, typeof(FacilityLot), FacilityLot.ClassName, "LotNo", "LotNo")]
    [ACClassConstructorInfo(
       new object[]
       {
            new object[] { "DelivNoteStateIndex", Global.ParamOption.Optional, typeof(short) }
       }
       )
    ]
    public class BSOInDeliveryNote : ACBSOvbNav
    {
        #region c´tors

        /// <summary>
        /// Initializes a new instance of the <see cref="BSOInDeliveryNote"/> class.
        /// </summary>
        /// <param name="acType">Type of the ac.</param>
        /// <param name="content">The content.</param>
        /// <param name="parentACObject">The parent AC object.</param>
        /// <param name="parameter">The parameter.</param>
        /// <param name="acIdentifier">The ac identifier.</param>
        public BSOInDeliveryNote(gip.core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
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

            _InDeliveryNoteManager = ACInDeliveryNoteManager.ACRefToServiceInstance(this);
            if (_InDeliveryNoteManager == null)
                throw new Exception("InDeliveryNoteManager not configured");

            _ACFacilityManager = FacilityManager.ACRefToServiceInstance(this);
            if (_ACFacilityManager == null)
                throw new Exception("FacilityManager not configured");

            _LabOrderManager = ACLabOrderManager.ACRefToServiceInstance(this);
            if (_LabOrderManager == null)
                throw new Exception("LabOrderManager not configured");

            _PickingManager = ACPickingManager.ACRefToServiceInstance(this);
            if (_PickingManager == null)
                throw new Exception("PickingManager not configured");


            if (Parameters != null && Parameters.Any())
                InitParams();

            Search();
            return true;
        }

        public override async Task<bool> ACDeInit(bool deleteACClassTask = false)
        {
            ACInDeliveryNoteManager.DetachACRefFromServiceInstance(this, _InDeliveryNoteManager);
            _InDeliveryNoteManager = null;
            FacilityManager.DetachACRefFromServiceInstance(this, _ACFacilityManager);
            _ACFacilityManager = null;
            ACLabOrderManager.DetachACRefFromServiceInstance(this, _LabOrderManager);
            _LabOrderManager = null;

            if (_PickingManager != null)
            {
                ACPickingManager.DetachACRefFromServiceInstance(this, _PickingManager);
                _PickingManager = null;
            }

            this._AccessBookingFacility = null;
            this._AccessDeliveryNotePos = null;
            this._AccessInOrderPos = null;
            this._BookingFacilityLotNo = null;
            this._BSOMsg = null;
            this._CurrentACMethodBookingDummy = null;
            this._CurrentDeliveryNotePos = null;
            this._CurrentFacilityBooking = null;
            this._CurrentFacilityPreBooking = null;
            this._CurrentInOrderPosFromPicking = null;
            this._PartialQuantity = null;
            this._SelectedDeliveryNotePos = null;
            this._SelectedFacilityBooking = null;
            this._SelectedFacilityBookingCharge = null;
            this._SelectedFacilityPreBooking = null;
            this._SelectedInOrderPosFromPicking = null;
            this._StateCompletelyAssigned = null;
            this._UnSavedAssignedPickingInOrderPos = null;
            this._UnSavedUnAssignedInOrderPos = null;
            _PreBookingAvailableQuantsList = null;
            _SelectedPreBookingAvailableQuants = null;
            if (_AccessPrimary != null)
                _AccessPrimary.NavSearchExecuting -= _AccessPrimary_NavSearchExecuting;
            var b = await base.ACDeInit(deleteACClassTask);
            if (_AccessDeliveryNotePos != null)
            {
                await _AccessDeliveryNotePos.ACDeInit(false);
                _AccessDeliveryNotePos = null;
            }
            if (_AccessInOrderPos != null)
            {
                await _AccessInOrderPos.ACDeInit(false);
                _AccessInOrderPos = null;
            }
            if (_AccessBookingFacility != null)
            {
                await _AccessBookingFacility.ACDeInit(false);
                _AccessBookingFacility = null;
            }
            if (_AccessPrimary != null)
            {
                await _AccessPrimary.ACDeInit(false);
                _AccessPrimary = null;
            }

            if (_AccessBookingFacilityLot != null)
            {
                _AccessBookingFacilityLot.NavSearchExecuted -= _AccessBookingFacilityLot_NavSearchExecuted;
                await _AccessBookingFacilityLot.ACDeInit(false);
                _AccessBookingFacilityLot = null;
            }

            _QuantDialogMaterial = null;
            return b;
        }

        public override object Clone()
        {
            BSOInDeliveryNote clone = base.Clone() as BSOInDeliveryNote;

            if (clone.AccessInOrderPos != null)
            {
                clone.AccessInOrderPos.NavACQueryDefinition.CopyFrom(this.AccessInOrderPos.NavACQueryDefinition, true, true, true);
                clone.AccessInOrderPos.NavSearch(DatabaseApp);
            }

            return clone;
        }

        public void InitParams()
        {
            object delivNoteStateIndex = Parameters["DelivNoteStateIndex"];
            if (delivNoteStateIndex != null)
                SelectedFilterDelivNoteState = FilterDelivNoteStateList.Where(c => (short)c.Value == (short)delivNoteStateIndex).FirstOrDefault();
        }
        #endregion

        #region Managers

        protected ACRef<ACInDeliveryNoteManager> _InDeliveryNoteManager = null;
        public ACInDeliveryNoteManager InDeliveryNoteManager
        {
            get
            {
                if (_InDeliveryNoteManager == null)
                    return null;
                return _InDeliveryNoteManager.ValueT;
            }
        }

        protected ACRef<ACComponent> _ACFacilityManager = null;
        public FacilityManager ACFacilityManager
        {
            get
            {
                if (_ACFacilityManager == null)
                    return null;
                return _ACFacilityManager.ValueT as FacilityManager;
            }
        }

        protected ACRef<ACLabOrderManager> _LabOrderManager = null;
        public ACLabOrderManager LabOrderManager
        {
            get
            {
                if (_LabOrderManager == null)
                    return null;
                return _LabOrderManager.ValueT;
            }
        }

        private ACRef<ACPickingManager> _PickingManager;
        protected ACPickingManager PickingManager
        {
            get
            {
                return _PickingManager?.ValueT;
            }
        }

        #endregion

        #region BSO->ACProperty

        #region DeliveryNote

        protected IQueryable<DeliveryNote> _AccessPrimary_NavSearchExecuting(IQueryable<DeliveryNote> result)
        {
            IQueryable<DeliveryNote> query = result as IQueryable<DeliveryNote>;
            if (query != null)
            {
                query.Include(c => c.MDDelivNoteState)
                    .Include(c => c.TourplanPos)
                    .Include(c => c.VisitorVoucher)
                    .Include(c => c.DeliveryCompanyAddress)
                    .Include(c => c.ShipperCompanyAddress)
                    .Include(c => c.Delivery2CompanyAddress)
                    .Include("DeliveryNotePos_DeliveryNote")
                    .Include("DeliveryNotePos_DeliveryNote.InOrderPos")
                    .Include("DeliveryNotePos_DeliveryNote.InOrderPos.Material");
            }
            if (FilterDelivNoteState.HasValue)
                result = result.Where(x => x.MDDelivNoteState.MDDelivNoteStateIndex == (short)FilterDelivNoteState.Value);
            return result;
        }


        public override IAccessNav AccessNav { get { return AccessPrimary; } }
        /// <summary>
        /// The _ access primary
        /// </summary>
        ACAccessNav<DeliveryNote> _AccessPrimary;
        /// <summary>
        /// Gets the access primary.
        /// </summary>
        /// <value>The access primary.</value>
        [ACPropertyAccessPrimary(690, DeliveryNote.ClassName, Description = "Navigation access to the DeliveryNote records (goods receipt delivery notes, sorted by delivery note number descending).")]
        public ACAccessNav<DeliveryNote> AccessPrimary
        {
            get
            {
                if (_AccessPrimary == null && ACType != null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQueryByClass(null, PrimaryNavigationquery(), ACType.ACIdentifier);
                    if (navACQueryDefinition != null)
                    {
                        navACQueryDefinition.CheckAndReplaceSortColumnsIfDifferent(NavigationqueryDefaultSort);
                        navACQueryDefinition.CheckAndReplaceFilterColumnsIfDifferent(NavigationqueryDefaultFilter);
                    }
                    _AccessPrimary = navACQueryDefinition.NewAccessNav<DeliveryNote>(DeliveryNote.ClassName, this);
                    _AccessPrimary.NavSearchExecuting += _AccessPrimary_NavSearchExecuting;
                }
                return _AccessPrimary;
            }
        }


        public List<ACFilterItem> NavigationqueryDefaultFilter
        {
            get
            {
                List<ACFilterItem> aCFilterItems = new List<ACFilterItem>();
                aCFilterItems.Add(new ACFilterItem(Global.FilterTypes.filter, "DeliveryNoteNo", Global.LogicalOperators.contains, Global.Operators.and, "", true, true));
                aCFilterItems.Add(new ACFilterItem(Global.FilterTypes.filter, "DeliveryNoteTypeIndex", Global.LogicalOperators.equal, Global.Operators.and, ((short)GlobalApp.DeliveryNoteType.Receipt).ToString(), true));
                aCFilterItems.Add(new ACFilterItem(Global.FilterTypes.filter, "Comment", Global.LogicalOperators.contains, Global.Operators.and, "", false, false));
                return aCFilterItems;
            }
        }

        private List<ACSortItem> NavigationqueryDefaultSort
        {
            get
            {
                List<ACSortItem> acSortItems = new List<ACSortItem>();
                acSortItems.Add(new ACSortItem("DeliveryNoteNo", Global.SortDirections.descending, true));
                return acSortItems;
            }
        }


        /// <summary>
        /// Gets or sets the current delivery note.
        /// </summary>
        /// <value>The current delivery note.</value>
        [ACPropertyCurrent(600, DeliveryNote.ClassName, Description = "The currently selected delivery note that is displayed and edited. All changes must be made on this entity before calling Save().")]
        public DeliveryNote CurrentDeliveryNote
        {
            get
            {
                if (AccessPrimary == null) return null; return AccessPrimary.Current;
            }
            set
            {
                if (AccessPrimary == null) return; AccessPrimary.Current = value;
                OnPropertyChanged("CurrentDeliveryNote");
                OnPropertyChanged("DeliveryNotePosList");
                RatingOnPropertyChanged();
                RefreshInOrderPosList();
                SelectedDeliveryNotePos = DeliveryNotePosList != null && DeliveryNotePosList.Any() ? DeliveryNotePosList.FirstOrDefault() : null;
            }
        }

        /// <summary>
        /// Gets the delivery note list.
        /// </summary>
        /// <value>The delivery note list.</value>
        [ACPropertyList(601, DeliveryNote.ClassName, Description = "Result list of the delivery note search (AccessPrimary.NavList).")]
        public IEnumerable<DeliveryNote> DeliveryNoteList
        {
            get
            {
                return AccessPrimary.NavList;
            }
        }

        /// <summary>
        /// Gets or sets the selected delivery note.
        /// </summary>
        /// <value>The selected delivery note.</value>
        [ACPropertySelected(602, DeliveryNote.ClassName, Description = "The delivery note currently selected in the search result list; setting it also sets CurrentDeliveryNote.")]
        public DeliveryNote SelectedDeliveryNote
        {
            get
            {
                if (AccessPrimary == null) return null; return AccessPrimary.Selected;
            }
            set
            {
                if (AccessPrimary == null) return; AccessPrimary.Selected = value;
                OnPropertyChanged("SelectedDeliveryNote");
            }
        }

        #region DeliveryNote -> Rating

        [ACPropertyInfo(603, DeliveryNote.ClassName, Description = "Rating score of the delivery company (supplier) of the current delivery note; setting a value creates/updates the Rating record, 0 removes it.")]
        public decimal DeliveryCompanyRating
        {
            get
            {
                decimal rating = 0;
                if (CurrentDeliveryNote != null && CurrentDeliveryNote.DeliveryCompanyAddressID != Guid.Empty)
                {
                    Rating item = CurrentDeliveryNote.Rating_DeliveryNote.Where(x => x.CompanyID == CurrentDeliveryNote.DeliveryCompanyAddress.CompanyID).FirstOrDefault();
                    if (item != null)
                        rating = item.Score;
                }
                return rating;
            }
            set
            {
                if (CurrentDeliveryNote != null && CurrentDeliveryNote.DeliveryCompanyAddressID != Guid.Empty)
                {
                    Rating item = CurrentDeliveryNote.Rating_DeliveryNote.Where(x => x.CompanyID == CurrentDeliveryNote.DeliveryCompanyAddress.CompanyID).FirstOrDefault();
                    if (item == null)
                    {
                        item = Rating.NewACObject(DatabaseApp, null);
                        item.CompanyID = CurrentDeliveryNote.DeliveryCompanyAddress.Company.CompanyID;
                        item.DeliveryNoteID = CurrentDeliveryNote.DeliveryNoteID;
                        DatabaseApp.Rating.Add(item);
                        CurrentDeliveryNote.Rating_DeliveryNote.Add(item);
                    }
                    else if (value == 0)
                    {
                        DatabaseApp.Rating.Remove(item);
                        CurrentDeliveryNote.Rating_DeliveryNote.Remove(item);
                    }
                    item.Score = value;
                    if (value > 0)
                        OnPropertyChanged("IsEnabledShowDeliveryCompanyRatingComplaint");
                }
            }
        }

        [ACPropertyInfo(604, DeliveryNote.ClassName, Description = "True if a delivery company address exists and a rating can be entered.")]
        public bool IsEnabledDeliveryCompanyRating
        {
            get
            {
                return CurrentDeliveryNote != null && CurrentDeliveryNote.DeliveryCompanyAddressID != Guid.Empty;
            }
        }

        [ACPropertyInfo(605, DeliveryNote.ClassName, Description = "Rating score of the shipper company (forwarder) of the current delivery note; setting a value creates/updates the Rating record, 0 removes it.")]
        public decimal ShipperCompanyRating
        {
            get
            {
                decimal rating = 0;
                if (CurrentDeliveryNote != null && CurrentDeliveryNote.ShipperCompanyAddress != null && CurrentDeliveryNote.ShipperCompanyAddressID != Guid.Empty)
                {
                    Rating item = CurrentDeliveryNote.Rating_DeliveryNote.Where(x => x.CompanyID == CurrentDeliveryNote.ShipperCompanyAddress.CompanyID).FirstOrDefault();
                    if (item != null)
                        rating = item.Score;
                }
                return rating;
            }
            set
            {
                if (CurrentDeliveryNote != null && CurrentDeliveryNote.ShipperCompanyAddressID != Guid.Empty)
                {
                    Rating item = CurrentDeliveryNote.Rating_DeliveryNote.Where(x => x.CompanyID == CurrentDeliveryNote.ShipperCompanyAddress.CompanyID).FirstOrDefault();
                    if (item == null)
                    {
                        item = Rating.NewACObject(DatabaseApp, null);
                        item.CompanyID = CurrentDeliveryNote.ShipperCompanyAddress.Company.CompanyID;
                        item.DeliveryNoteID = CurrentDeliveryNote.DeliveryNoteID;
                        DatabaseApp.Rating.Add(item);
                        CurrentDeliveryNote.Rating_DeliveryNote.Add(item);
                    }
                    else if (value == 0)
                    {
                        DatabaseApp.Rating.Remove(item);
                        CurrentDeliveryNote.Rating_DeliveryNote.Remove(item);
                    }
                    item.Score = value;
                    if (value > 0)
                        OnPropertyChanged("IsEnabledShowShipperCompanyRatingComplaint");
                }
            }
        }

        [ACPropertyInfo(606, DeliveryNote.ClassName, Description = "True if a shipper company address exists and a rating can be entered.")]
        public bool IsEnabledShipperCompanyRating
        {
            get
            {
                return CurrentDeliveryNote != null && CurrentDeliveryNote.ShipperCompanyAddressID != Guid.Empty;
            }
        }

        [ACPropertyInfo(607, DeliveryNote.ClassName, Description = "Rating score of the finisher company (second delivery address) of the current delivery note; setting a value creates/updates the Rating record, 0 removes it.")]
        public decimal FinisherCompanyRating
        {
            get
            {
                decimal rating = 0;
                if (CurrentDeliveryNote != null && CurrentDeliveryNote.Delivery2CompanyAddress != null && CurrentDeliveryNote.Delivery2CompanyAddressID != null)
                {
                    Rating item = CurrentDeliveryNote.Rating_DeliveryNote.Where(x => x.CompanyID == CurrentDeliveryNote.Delivery2CompanyAddress.CompanyID).FirstOrDefault();
                    if (item != null)
                        rating = item.Score;
                }
                return rating;
            }
            set
            {
                if (CurrentDeliveryNote != null && CurrentDeliveryNote.Delivery2CompanyAddressID != null)
                {
                    Rating item = CurrentDeliveryNote.Rating_DeliveryNote.Where(x => x.CompanyID == CurrentDeliveryNote.Delivery2CompanyAddress.CompanyID).FirstOrDefault();
                    if (item == null)
                    {
                        item = Rating.NewACObject(DatabaseApp, null);
                        item.CompanyID = CurrentDeliveryNote.Delivery2CompanyAddress.Company.CompanyID;
                        item.DeliveryNoteID = CurrentDeliveryNote.DeliveryNoteID;
                        DatabaseApp.Rating.Add(item);
                        CurrentDeliveryNote.Rating_DeliveryNote.Add(item);
                    }
                    else if (value == 0)
                    {
                        DatabaseApp.Rating.Remove(item);
                        CurrentDeliveryNote.Rating_DeliveryNote.Remove(item);
                    }
                    item.Score = value;
                    if (value > 0)
                        OnPropertyChanged("IsEnabledFinisherCompanyRating");
                }
            }
        }

        [ACPropertyInfo(608, DeliveryNote.ClassName, Description = "True if a finisher company address exists and a rating can be entered.")]
        public bool IsEnabledFinisherCompanyRating
        {
            get
            {
                return CurrentDeliveryNote != null && CurrentDeliveryNote.Delivery2CompanyAddressID != null;
            }
        }

        private void RatingOnPropertyChanged()
        {
            OnPropertyChanged("DeliveryCompanyRating");
            OnPropertyChanged("ShipperCompanyRating");
            OnPropertyChanged("FinisherCompanyRating");
            OnPropertyChanged("IsEnabledDeliveryCompanyRating");
            OnPropertyChanged("IsEnabledShipperCompanyRating");
            OnPropertyChanged("IsEnabledFinisherCompanyRating");
            OnPropertyChanged("IsEnabledShowDeliveryCompanyRatingComplaint");
            OnPropertyChanged("IsEnabledShowShipperCompanyRatingComplaint");
            OnPropertyChanged("IsEnabledShowFinisherCompanyRatingComplaint");
        }

        #region DeliveryNote -> Rating -> Rating Complaint

        [ACMethodInfo(DeliveryNote.ClassName, "en{'Rating Complaint'}de{'Beanstandung'}", 999, Description = "Opens the rating complaint dialog for the delivery company (supplier) of the current delivery note.")]
        public void ShowDeliveryCompanyRatingComplaint()
        {
            Rating item = CurrentDeliveryNote.Rating_DeliveryNote.Where(x => x.CompanyID == CurrentDeliveryNote.DeliveryCompanyAddress.CompanyID).FirstOrDefault();
            ShowRatingComplaintBSO(item);
        }

        [ACMethodInfo(DeliveryNote.ClassName, "en{'Rating Complaint'}de{'Beanstandung'}", 999, Description = "Opens the rating complaint dialog for the shipper company (forwarder) of the current delivery note.")]
        public void ShowShipperCompanyRatingComplaint()
        {
            Rating item = CurrentDeliveryNote.Rating_DeliveryNote.Where(x => x.CompanyID == CurrentDeliveryNote.ShipperCompanyAddress.CompanyID).FirstOrDefault();
            ShowRatingComplaintBSO(item);
        }

        [ACMethodInfo(DeliveryNote.ClassName, "en{'Rating Complaint'}de{'Beanstandung'}", 999, Description = "Opens the rating complaint dialog for the finisher company (second delivery address) of the current delivery note.")]
        public void ShowFinisherCompanyRatingComplaint()
        {
            Rating item = CurrentDeliveryNote.Rating_DeliveryNote.Where(x => x.CompanyID == CurrentDeliveryNote.Delivery2CompanyAddress.CompanyID).FirstOrDefault();
            ShowRatingComplaintBSO(item);
        }

        private void ShowRatingComplaintBSO(Rating item)
        {
            ACComponent childBSO = ACUrlCommand("?BSORatingComplaint_Child") as ACComponent;
            if (childBSO == null)
            {
                childBSO = StartComponent("BSORatingComplaint_Child", null, new object[] { }) as ACComponent;
            }
            if (childBSO != null)
            {
                childBSO.ACUrlCommand("!OpenAsModal", item);
            }
        }

        public bool IsEnabledShowDeliveryCompanyRatingComplaint()
        {
            return DeliveryCompanyRating > 0;
        }
        public bool IsEnabledShowShipperCompanyRatingComplaint()
        {
            return ShipperCompanyRating > 0;
        }

        public bool IsEnabledShowFinisherCompanyRating()
        {
            return FinisherCompanyRating > 0;
        }

        #endregion
        #endregion

        #region Properties -> FilterDelivNoteState

        public gip.mes.datamodel.MDDelivNoteState.DelivNoteStates? FilterDelivNoteState
        {
            get
            {
                if (SelectedFilterDelivNoteState == null)
                    return null;
                return (gip.mes.datamodel.MDDelivNoteState.DelivNoteStates)Enum.Parse(typeof(gip.mes.datamodel.MDDelivNoteState.DelivNoteStates), SelectedFilterDelivNoteState.Value.ToString());
            }
        }


        private ACValueItem _SelectedFilterDelivNoteState;
        [ACPropertySelected(9999, "FilterDelivNoteState", "en{'Delivery state'}de{'Lieferstatus'}", Description = "Filter: limits the delivery note search to the selected delivery note state.")]
        public ACValueItem SelectedFilterDelivNoteState
        {
            get
            {
                return _SelectedFilterDelivNoteState;
            }
            set
            {
                if (_SelectedFilterDelivNoteState != value)
                {
                    _SelectedFilterDelivNoteState = value;
                    OnPropertyChanged("SelectedFilterDelivNoteState");
                }
            }
        }


        private ACValueItemList _FilterDelivNoteStateList;
        [ACPropertyList(9999, "FilterDelivNoteState", Description = "List of available delivery note states for the state filter.")]
        public ACValueItemList FilterDelivNoteStateList
        {
            get
            {
                if (_FilterDelivNoteStateList == null)
                {
                    _FilterDelivNoteStateList = new ACValueItemList("DelivNoteStatesList");
                    _FilterDelivNoteStateList.AddRange(DatabaseApp.MDDelivNoteState.ToList().Select(x => new ACValueItem(x.MDDelivNoteStateName, x.MDDelivNoteStateIndex, null)).ToList());
                }
                return _FilterDelivNoteStateList;
            }
        }

        [ACPropertyInfo(301, nameof(FilterComment), ConstApp.Comment, Description = "Filter: search text for the Comment column of the delivery note.")]
        public string FilterComment
        {
            get
            {
                return AccessPrimary.NavACQueryDefinition.GetSearchValue<string>("Comment");
            }
            set
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>("Comment");
                if (tmp != value)
                {
                    AccessPrimary.NavACQueryDefinition.SetSearchValue<string>("Comment", value);
                    OnPropertyChanged();
                }
            }
        }
        #endregion


        #endregion

        #region DeliveryNotePos

        /// <summary>
        /// The _ access delivery note pos
        /// </summary>
        ACAccess<DeliveryNotePos> _AccessDeliveryNotePos;
        /// <summary>
        /// Gets the access delivery note pos.
        /// </summary>
        /// <value>The access delivery note pos.</value>
        [ACPropertyAccess(691, "DeliveryNotePos", Description = "Access to the DeliveryNotePos positions of the current delivery note.")]
        public ACAccess<DeliveryNotePos> AccessDeliveryNotePos
        {
            get
            {
                if (_AccessDeliveryNotePos == null && ACType != null)
                {
                    ACQueryDefinition acQueryDefinition = AccessPrimary.NavACQueryDefinition.ACUrlCommand(Const.QueryPrefix + DeliveryNotePos.ClassName) as ACQueryDefinition;
                    _AccessDeliveryNotePos = acQueryDefinition.NewAccess<DeliveryNotePos>("DeliveryNotePos", this);
                }
                return _AccessDeliveryNotePos;
            }
        }

        /// <summary>
        /// The _ current delivery note pos
        /// </summary>
        DeliveryNotePos _CurrentDeliveryNotePos;
        /// <summary>
        /// Gets or sets the current delivery note pos.
        /// </summary>
        /// <value>The current delivery note pos.</value>
        [ACPropertyCurrent(610, "DeliveryNotePos", Description = "The currently edited delivery note position; the goods receipt booking and lab order functions operate on this position.")]
        public DeliveryNotePos CurrentDeliveryNotePos
        {
            get
            {
                return _CurrentDeliveryNotePos;
            }
            set
            {
                _CurrentDeliveryNotePos = value;
                OnPropertyChanged("CurrentDeliveryNotePos");
                OnPropertyChanged("FacilityPreBookingList");
                if (FacilityPreBookingList != null && FacilityPreBookingList.Any())
                    SelectedFacilityPreBooking = FacilityPreBookingList.First();
                RefreshFilterFacilityAccess();
                if (AccessBookingFacilityLot != null)
                    RefreshFilterFacilityLotAccess(_AccessBookingFacilityLot);
                OnPropertyChanged("BookingFacilityList");
                OnPropertyChanged("FacilityBookingList");
            }
        }

        /// <summary>
        /// Gets the delivery note pos list.
        /// </summary>
        /// <value>The delivery note pos list.</value>
        [ACPropertyList(611, "DeliveryNotePos", Description = "All positions of the current delivery note.")]
        public IEnumerable<DeliveryNotePos> DeliveryNotePosList
        {
            get
            {
                if (CurrentDeliveryNote == null)
                    return null;

                return CurrentDeliveryNote.DeliveryNotePos_DeliveryNote.ToList();
            }
        }

        /// <summary>
        /// The _ selected delivery note pos
        /// </summary>
        DeliveryNotePos _SelectedDeliveryNotePos;
        /// <summary>
        /// Gets or sets the selected delivery note pos.
        /// </summary>
        /// <value>The selected delivery note pos.</value>
        [ACPropertySelected(612, "DeliveryNotePos", Description = "The delivery note position selected in the position list; setting it also sets CurrentDeliveryNotePos.")]
        public DeliveryNotePos SelectedDeliveryNotePos
        {
            get
            {
                return _SelectedDeliveryNotePos;
            }
            set
            {
                if (_SelectedDeliveryNotePos != value)
                {
                    _SelectedDeliveryNotePos = value;
                    if (
                        _SelectedDeliveryNotePos != null &&
                        _SelectedDeliveryNotePos.InOrderPos != null
                        && (_SelectedDeliveryNotePos as VBEntityObject).EntityState == EntityState.Unchanged)
                        _SelectedDeliveryNotePos.InOrderPos.LabOrder_InOrderPos.AutoLoad(_SelectedDeliveryNotePos.InOrderPos.LabOrder_InOrderPosReference, _SelectedDeliveryNotePos);
                    OnPropertyChanged("SelectedDeliveryNotePos");
                }
                CurrentDeliveryNotePos = value;
            }
        }

        #endregion

        #region Open Order lines
        /// <summary>
        /// The _ access delivery note pos
        /// </summary>
        ACAccessNav<InOrderPos> _AccessInOrderPos;
        /// <summary>
        /// Gets the access delivery note pos.
        /// </summary>
        /// <value>The access delivery note pos.</value>
        [ACPropertyAccess(692, InOrderPos.ClassName, Description = "Access to the open purchase order positions (InOrderPos) that can be assigned to the delivery note.")]
        public ACAccessNav<InOrderPos> AccessInOrderPos
        {
            get
            {
                if (_AccessInOrderPos == null && ACType != null)
                {
                    ACQueryDefinition acQueryDef = Root.Queries.CreateQuery(null, Const.QueryPrefix + "InOrderPosOpen", ACType.ACIdentifier);
                    if (acQueryDef != null)
                    {
                        acQueryDef.CheckAndReplaceColumnsIfDifferent(AccessInOrderPosDefaultFilter, AccessInOrderPosDefaultSort, true, true);
                    }

                    _AccessInOrderPos = acQueryDef.NewAccessNav<InOrderPos>(InOrderPos.ClassName, this);
                    _AccessInOrderPos.AutoSaveOnNavigation = false;
                    _AccessInOrderPos.NavSearch(DatabaseApp);
                }
                return _AccessInOrderPos;
            }
        }

        protected virtual List<ACFilterItem> AccessInOrderPosDefaultFilter
        {
            get
            {
                return new List<ACFilterItem>()
                {
                    new ACFilterItem(Global.FilterTypes.filter, "MDDelivPosState\\MDDelivPosStateIndex", Global.LogicalOperators.lessThan, Global.Operators.and, ((short) MDDelivPosState.DelivPosStates.CompletelyAssigned).ToString(), true),
                    new ACFilterItem(Global.FilterTypes.parenthesisOpen, null, Global.LogicalOperators.none, Global.Operators.and, null, true),
                        new ACFilterItem(Global.FilterTypes.parenthesisOpen, null, Global.LogicalOperators.none, Global.Operators.or, null, true),
                            new ACFilterItem(Global.FilterTypes.filter, "InOrderPos1_ParentInOrderPos", Global.LogicalOperators.isNull, Global.Operators.and, "", true),
                            new ACFilterItem(Global.FilterTypes.filter, InOrder.ClassName + "\\" + MDInOrderType.ClassName + "\\OrderTypeIndex", Global.LogicalOperators.notEqual, Global.Operators.and, ((short) GlobalApp.OrderTypes.Contract).ToString(), true),
                        new ACFilterItem(Global.FilterTypes.parenthesisClose, null, Global.LogicalOperators.none, Global.Operators.or, null, true),
                        new ACFilterItem(Global.FilterTypes.parenthesisOpen, null, Global.LogicalOperators.none, Global.Operators.or, null, true),
                            new ACFilterItem(Global.FilterTypes.filter, "InOrderPos1_ParentInOrderPos", Global.LogicalOperators.isNotNull, Global.Operators.and, "", true),
                            new ACFilterItem(Global.FilterTypes.filter, "InOrderPos1_ParentInOrderPos\\" + InOrder.ClassName + "\\" + MDInOrderType.ClassName + "\\OrderTypeIndex", Global.LogicalOperators.equal, Global.Operators.and, ((short) GlobalApp.OrderTypes.Contract).ToString(), true),
                        new ACFilterItem(Global.FilterTypes.parenthesisClose, null, Global.LogicalOperators.none, Global.Operators.or, null, true),
                    new ACFilterItem(Global.FilterTypes.parenthesisClose, null, Global.LogicalOperators.none, Global.Operators.and, null, true),
                    new ACFilterItem(Global.FilterTypes.filter, _CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual, Global.Operators.and, "", true),
                    new ACFilterItem(Global.FilterTypes.filter, _CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual, Global.Operators.and, "", true),
                    new ACFilterItem(Global.FilterTypes.filter, _CTransportModeProperty, Global.LogicalOperators.equal, Global.Operators.and, "", true),
                    new ACFilterItem(Global.FilterTypes.parenthesisOpen, null, Global.LogicalOperators.none, Global.Operators.and, null, true),
                    new ACFilterItem(Global.FilterTypes.filter, _CMaterialNoProperty, Global.LogicalOperators.contains, Global.Operators.or, "", true),
                    new ACFilterItem(Global.FilterTypes.filter, _CMaterialNameProperty, Global.LogicalOperators.contains, Global.Operators.or, "", true),
                    new ACFilterItem(Global.FilterTypes.parenthesisClose, null, Global.LogicalOperators.none, Global.Operators.and, null, true),
            };
            }
        }

        protected virtual List<ACSortItem> AccessInOrderPosDefaultSort
        {
            get
            {
                return new List<ACSortItem>()
                {
                    new ACSortItem("TargetDeliveryDate", Global.SortDirections.ascending, true),
                    new ACSortItem("Material\\MaterialNo", Global.SortDirections.ascending, true),
                };
            }
        }

        /// <summary>
        /// Gets or sets the current in order pos.
        /// </summary>
        /// <value>The current in order pos.</value>
        [ACPropertyCurrent(613, InOrderPos.ClassName, Description = "The open purchase order position currently selected for assignment (AssignInOrderPos).")]
        public InOrderPos CurrentInOrderPos
        {
            get
            {
                if (AccessInOrderPos == null)
                    return null;
                return AccessInOrderPos.Current;
            }
            set
            {
                if (AccessInOrderPos != null)
                    AccessInOrderPos.Current = value;
                OnPropertyChanged("CurrentInOrderPos");
            }
        }

        MDDelivPosState _StateCompletelyAssigned = null;
        MDDelivPosState StateCompletelyAssigned
        {
            get
            {
                if (_StateCompletelyAssigned != null)
                    return _StateCompletelyAssigned;
                var queryDelivStateAssigned = DatabaseApp.MDDelivPosState.Where(c => c.MDDelivPosStateIndex == (Int16)MDDelivPosState.DelivPosStates.CompletelyAssigned);
                _StateCompletelyAssigned = queryDelivStateAssigned.FirstOrDefault();
                return _StateCompletelyAssigned;
            }
        }

        /// <summary>
        /// Gets the in order pos list.
        /// </summary>
        /// <value>The in order pos list.</value>
        [ACPropertyList(614, InOrderPos.ClassName, Description = "List of open purchase order positions (not yet completely assigned), sorted by target delivery date and material number.")]
        public IEnumerable<InOrderPos> InOrderPosList
        {
            get
            {
                if (AccessInOrderPos == null)
                    return null;
                if (CurrentDeliveryNote != null)
                {
                    IEnumerable<InOrderPos> addedPositions = CurrentDeliveryNote.DeliveryNotePos_DeliveryNote.Where(c => c.EntityState == EntityState.Added
                        && c.InOrderPos != null
                        && c.InOrderPos.InOrderPos1_ParentInOrderPos != null
                        && c.InOrderPos.InOrderPos1_ParentInOrderPos.MDDelivPosState == StateCompletelyAssigned
                        ).Select(c => c.InOrderPos.InOrderPos1_ParentInOrderPos);
                    if (addedPositions.Any())
                    {
                        if (_UnSavedUnAssignedInOrderPos.Any())
                            return AccessInOrderPos.NavList.Except(addedPositions).Union(_UnSavedUnAssignedInOrderPos);
                        else
                            return AccessInOrderPos.NavList.Except(addedPositions);
                    }
                    else if (_UnSavedUnAssignedInOrderPos.Any())
                    {
                        return AccessInOrderPos.NavList.Union(_UnSavedUnAssignedInOrderPos);
                    }
                }
                return AccessInOrderPos.NavList;
            }
        }

        /// <summary>
        /// Gets or sets the selected in order pos.
        /// </summary>
        /// <value>The selected in order pos.</value>
        [ACPropertySelected(615, InOrderPos.ClassName, Description = "The purchase order position selected in the open order lines list; setting it also sets CurrentInOrderPos.")]
        public InOrderPos SelectedInOrderPos
        {
            get
            {
                if (AccessInOrderPos == null)
                    return null;
                return AccessInOrderPos.Selected;
            }
            set
            {
                if (AccessInOrderPos != null)
                    AccessInOrderPos.Selected = value;
                OnPropertyChanged("SelectedInOrderPos");
                CurrentInOrderPos = value;
            }
        }


        #region Filter
        public const string _CMaterialNoProperty = Material.ClassName + "\\MaterialNo";
        public const string _CMaterialNameProperty = Material.ClassName + "\\MaterialName1";
        [ACPropertyInfo(713, "Filter", "en{'Material'}de{'Material'}", Description = "Filter for the open order lines: searches material number and material name.")]
        public string FilterMaterial
        {
            get
            {
                return AccessInOrderPos.NavACQueryDefinition.GetSearchValue<string>(_CMaterialNoProperty);
            }
            set
            {
                string tmp = AccessInOrderPos.NavACQueryDefinition.GetSearchValue<string>(_CMaterialNoProperty);
                if (tmp != value)
                {
                    AccessInOrderPos.NavACQueryDefinition.SetSearchValue<string>(_CMaterialNoProperty, value);
                    AccessInOrderPos.NavACQueryDefinition.SetSearchValue<string>(_CMaterialNameProperty, value);
                    OnPropertyChanged("FilterMaterial");
                }
            }
        }


        [ACPropertyList(616, "TransportMode", Description = "List of transport modes for the open order lines filter.")]
        public IEnumerable<MDTransportMode> MDTransportModeList
        {
            get
            {
                return DatabaseApp.MDTransportMode.ToList();
            }
        }


        public const string _CTransportModeProperty = "MDTransportMode\\MDKey";
        [ACPropertySelected(617, "TransportMode", "en{'Filter mode of transport'}de{'Filter Transportart'}", Description = "Filter for the open order lines: limits to the selected mode of transport.")]
        public MDTransportMode FilterTransportMode
        {
            get
            {
                string tmp = AccessInOrderPos.NavACQueryDefinition.GetSearchValue<string>(_CTransportModeProperty, Global.LogicalOperators.equal);
                if (String.IsNullOrEmpty(tmp))
                    return null;
                return DatabaseApp.MDTransportMode.Where(c => c.MDKey == tmp).FirstOrDefault();
            }

            set
            {
                string tmp = AccessInOrderPos.NavACQueryDefinition.GetSearchValue<string>(_CTransportModeProperty, Global.LogicalOperators.equal);
                if (value == null)
                {
                    if (!string.IsNullOrEmpty(tmp))
                    {
                        AccessInOrderPos.NavACQueryDefinition.SetSearchValue(_CTransportModeProperty, Global.LogicalOperators.equal, "");
                        OnPropertyChanged("FilterTransportMode");
                    }
                }
                else
                {
                    if (tmp != value.MDKey)
                    {
                        AccessInOrderPos.NavACQueryDefinition.SetSearchValue(_CTransportModeProperty, Global.LogicalOperators.equal, value.MDKey);
                        OnPropertyChanged("FilterTransportMode");
                    }
                }
            }
        }


        public const string _CTargetDeliveryDateProperty = "TargetDeliveryDate";

        [ACPropertyInfo(618, "", "en{'Deliv.date from'}de{'Lieferdatum von'}", Description = "Filter for the open order lines: target delivery date from.")]
        public DateTime? FilterDelivDateFrom
        {
            get
            {
                string tmp = AccessInOrderPos.NavACQueryDefinition.GetSearchValue<string>(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual);
                if (String.IsNullOrEmpty(tmp))
                    return null;
                return AccessInOrderPos.NavACQueryDefinition.GetSearchValue<DateTime>(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual);
            }
            set
            {
                string tmp = AccessInOrderPos.NavACQueryDefinition.GetSearchValue<string>(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual);
                if (String.IsNullOrEmpty(tmp))
                {
                    if (value.HasValue)
                    {
                        AccessInOrderPos.NavACQueryDefinition.SetSearchValue<DateTime>(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual, value.Value);
                        OnPropertyChanged("FilterDelivDateFrom");
                    }
                }
                else
                {
                    if (value.HasValue)
                    {
                        DateTime tmpdt = AccessInOrderPos.NavACQueryDefinition.GetSearchValue<DateTime>(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual);
                        if (tmpdt != value.Value)
                        {
                            AccessInOrderPos.NavACQueryDefinition.SetSearchValue(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual, value.Value);
                            OnPropertyChanged("FilterDelivDateFrom");
                        }
                    }
                    else
                    {
                        AccessInOrderPos.NavACQueryDefinition.SetSearchValue(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual, "");
                        OnPropertyChanged("FilterDelivDateFrom");
                    }
                }
            }
        }

        [ACPropertyInfo(619, "", "en{'Deliv.date to'}de{'Lieferdatum bis'}", Description = "Filter for the open order lines: target delivery date to.")]
        public DateTime? FilterDelivDateTo
        {
            get
            {
                string tmp = AccessInOrderPos.NavACQueryDefinition.GetSearchValue<string>(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual);
                if (String.IsNullOrEmpty(tmp))
                    return null;
                return AccessInOrderPos.NavACQueryDefinition.GetSearchValue<DateTime>(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual);
            }
            set
            {
                string tmp = AccessInOrderPos.NavACQueryDefinition.GetSearchValue<string>(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual);
                if (String.IsNullOrEmpty(tmp))
                {
                    if (value.HasValue)
                    {
                        AccessInOrderPos.NavACQueryDefinition.SetSearchValue(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual, value.Value);
                        OnPropertyChanged("FilterDelivDateTo");
                    }
                }
                else
                {
                    if (value.HasValue)
                    {
                        DateTime tmpdt = AccessInOrderPos.NavACQueryDefinition.GetSearchValue<DateTime>(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual);
                        if (tmpdt != value)
                        {
                            AccessInOrderPos.NavACQueryDefinition.SetSearchValue(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual, value.Value);
                            OnPropertyChanged("FilterDelivDateTo");
                        }
                    }
                    else
                    {
                        AccessInOrderPos.NavACQueryDefinition.SetSearchValue(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual, "");
                        OnPropertyChanged("FilterDelivDateTo");
                    }
                }
            }
        }
        #endregion

        #endregion

        #region InOrderPos from Picking
        InOrderPos _CurrentInOrderPosFromPicking;
        /// <summary>
        /// Gets or sets the current in order pos.
        /// </summary>
        /// <value>The current in order pos.</value>
        [ACPropertyCurrent(620, "InOrderPosFromPicking", Description = "The picking position currently selected for assignment via AssignPicking.")]
        public InOrderPos CurrentInOrderPosFromPicking
        {
            get
            {
                return _CurrentInOrderPosFromPicking;
            }
            set
            {
                _CurrentInOrderPosFromPicking = value;
                OnPropertyChanged("CurrentInOrderPosFromPicking");
            }
        }

        /// <summary>
        /// Gets the in order pos list.
        /// </summary>
        /// <value>The in order pos list.</value>
        [ACPropertyList(622, "InOrderPosFromPicking", Description = "List of open picking positions that can be assigned to the delivery note.")]
        public IEnumerable<InOrderPos> InOrderPosFromPickingList
        {
            get
            {
                var query = DatabaseApp.PickingPos.Where(c => (c.Picking.MDPickingType.MDPickingTypeIndex == (short)GlobalApp.PickingType.Receipt
                                                            || c.Picking.MDPickingType.MDPickingTypeIndex == (short)GlobalApp.PickingType.ReceiptVehicle)
                                                          && c.InOrderPos != null
                                                          && c.InOrderPos.InOrderPos1_ParentInOrderPos != null
                                                          && !c.InOrderPos.InOrderPos1_ParentInOrderPos.DeliveryNotePos_InOrderPos.Any())
                                             .Select(c => c.InOrderPos.InOrderPos1_ParentInOrderPos)
                                             .ToList().Distinct(); // Distinct auf Clientseite ausführen lassen (nach ToList), weil SQL-Server Abfrage nicht auswerten kann wenn Distinct vorher aufgerufen wird (= Serverseitig ausgeführt werden soll)
                if (query.Any())
                {
                    if (_UnSavedAssignedPickingInOrderPos.Count <= 0)
                        return query;
                    else
                        return query.Except(_UnSavedAssignedPickingInOrderPos);
                }
                else
                    return _UnSavedAssignedPickingInOrderPos;
            }
        }

        InOrderPos _SelectedInOrderPosFromPicking;
        /// <summary>
        /// Gets or sets the selected in order pos.
        /// </summary>
        /// <value>The selected in order pos.</value>
        [ACPropertySelected(623, "InOrderPosFromPicking", Description = "The picking position selected in the picking list; setting it also sets CurrentInOrderPosFromPicking.")]
        public InOrderPos SelectedInOrderPosFromPicking
        {
            get
            {
                return _SelectedInOrderPosFromPicking;
            }
            set
            {
                _SelectedInOrderPosFromPicking = value;
                OnPropertyChanged("SelectedInOrderPosFromPicking");
            }
        }
        #endregion

        #region FacilityPreBooking
        FacilityPreBooking _CurrentFacilityPreBooking;
        [ACPropertyCurrent(624, "FacilityPreBooking", Description = "The current (not yet posted) pre-booking of the selected delivery note position; its booking parameters are exposed via CurrentACMethodBooking.")]
        public FacilityPreBooking CurrentFacilityPreBooking
        {
            get
            {
                return _CurrentFacilityPreBooking;
            }
            set
            {
                if (_CurrentFacilityPreBooking != value)
                {
                    if (_CurrentFacilityPreBooking != null && _CurrentFacilityPreBooking.ACMethodBooking != null)
                        _CurrentFacilityPreBooking.ACMethodBooking.PropertyChanged -= ACMethodBooking_PropertyChanged;

                    _CurrentFacilityPreBooking = value;
                    OnPropertyChanged("CurrentFacilityPreBooking");
                    OnPropertyChanged("CurrentACMethodBooking");
                    OnPropertyChanged("BookableFacilityLots");

                    RefreshFilterFacilityAccess();
                    if (AccessBookingFacilityLot != null)
                        RefreshFilterFacilityLotAccess(_AccessBookingFacilityLot);

                    if (_CurrentFacilityPreBooking != null && _CurrentFacilityPreBooking.ACMethodBooking != null)
                        _CurrentFacilityPreBooking.ACMethodBooking.PropertyChanged += ACMethodBooking_PropertyChanged;

                    OnPropertyChanged("BookingFacilityList");
                }
            }
        }

        /// <summary>
        /// Gets the in order pos list.
        /// </summary>
        /// <value>The in order pos list.</value>
        [ACPropertyList(625, "FacilityPreBooking", Description = "List of the not yet posted pre-bookings of the selected delivery note position.")]
        public IEnumerable<FacilityPreBooking> FacilityPreBookingList
        {
            get
            {
                if ((CurrentDeliveryNotePos == null) || (CurrentDeliveryNotePos.InOrderPos == null))
                    return null;
                return CurrentDeliveryNotePos.InOrderPos.FacilityPreBooking_InOrderPos.ToList();
            }
        }

        FacilityPreBooking _SelectedFacilityPreBooking;
        [ACPropertySelected(626, "FacilityPreBooking", Description = "The pre-booking selected in the pre-booking list.")]
        public FacilityPreBooking SelectedFacilityPreBooking
        {
            get
            {
                return _SelectedFacilityPreBooking;
            }
            set
            {
                _SelectedFacilityPreBooking = value;
                OnPropertyChanged("SelectedFacilityPreBooking");
                CurrentFacilityPreBooking = value;
                OnPropertyChanged("BookingFacilityList");
                OnPropertyChanged("InwardFacilityChargeList");
                if (AccessBookingFacilityLot != null)
                    AccessBookingFacilityLot.NavSearch(DatabaseApp);
            }
        }

        ACMethodBooking _CurrentACMethodBookingDummy = null; // Dummy-Parameter notwendig, damit Bindung an Oberfläche erfolgen kann, da abgeleitete Klasse
        [ACPropertyInfo(627, "", "en{'Posting parameter'}de{'Buchungsparameter'}", Description = "Booking parameters of the current pre-booking (inward facility, facility charge, lot, quantity, split no.). If no pre-booking exists a dummy instance is returned for UI binding.")]
        public ACMethodBooking CurrentACMethodBooking
        {
            get
            {
                if (CurrentFacilityPreBooking == null)
                {
                    if (_CurrentACMethodBookingDummy != null)
                        return _CurrentACMethodBookingDummy;
                    if (InDeliveryNoteManager != null)
                    {
                        ACMethodBooking acMethodClone = InDeliveryNoteManager.BookParamInwardMovementClone(this.ACFacilityManager, this.DatabaseApp);
                        if (acMethodClone != null)
                            _CurrentACMethodBookingDummy = acMethodClone.Clone() as ACMethodBooking;
                        return _CurrentACMethodBookingDummy;
                    }
                }
                _CurrentACMethodBookingDummy = null;

                return CurrentFacilityPreBooking?.ACMethodBooking as ACMethodBooking;
            }
            set
            {
                if (CurrentFacilityPreBooking != null)
                    CurrentFacilityPreBooking.ACMethodBooking = value;
                else
                    _CurrentACMethodBookingDummy = null;
                OnPropertyChanged("CurrentACMethodBooking");
            }
        }

        bool _UpdatingControlModeBooking = false;
        private void ACMethodBooking_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (_UpdatingControlModeBooking)
                return;
            try
            {
                if (e.PropertyName == "InwardFacility")
                {
                    _UpdatingControlModeBooking = true;
                    OnPropertyChanged("InwardFacilityChargeList");
                    OnPropertyChanged("BookableFacilityLots");
                    if (CurrentACMethodBooking != null)
                    {
                        CurrentACMethodBooking.OnEntityPropertyChanged("InwardFacility");
                        CurrentACMethodBooking.OnEntityPropertyChanged("InwardFacilityCharge");
                        CurrentACMethodBooking.OnEntityPropertyChanged("InwardFacilityLot");
                    }
                }
            }
            finally
            {
                _UpdatingControlModeBooking = false;
            }
        }


        private bool _BookingFilterMaterial = true;
        [ACPropertyInfo(628, "", "en{'Only show bins with material'}de{'Zeige Lagerpätze mit Material'}", Description = "If true the booking facility list is filtered to bins/containers that contain the material of the position, otherwise all storage bins are shown.")]
        public bool BookingFilterMaterial
        {
            get
            {
                return _BookingFilterMaterial;
            }
            set
            {
                _BookingFilterMaterial = value;
                OnPropertyChanged("BookingFilterMaterial");
                RefreshFilterFacilityAccess();
                OnPropertyChanged("BookingFacilityList");
                OnPropertyChanged("InwardFacilityChargeList");
            }
        }


        [ACPropertyList(612, "InwardFacilityCharge", Description = "Facility charges (quants) of the inward facility that match the material of the current position.")]
        public IEnumerable<FacilityCharge> InwardFacilityChargeList
        {
            get
            {
                if (CurrentACMethodBooking == null || CurrentACMethodBooking.InwardFacility == null || CurrentDeliveryNotePos.Material == null)
                    return null;
                return CurrentACMethodBooking.InwardFacility.FacilityCharge_Facility
                    .Where(x => x.MaterialID == CurrentDeliveryNotePos.Material.MaterialID && !x.NotAvailable).OrderByDescending(x => x.InsertDate);
            }
        }


        /// <summary>
        /// The _ access delivery note pos
        /// </summary>
        ACAccessNav<Facility> _AccessBookingFacility;
        /// <summary>
        /// Gets the access delivery note pos.
        /// </summary>
        /// <value>The access delivery note pos.</value>
        [ACPropertyAccess(629, "BookingFacility", Description = "Access to the facilities (storage bins/containers) offered as booking target for the inward movement.")]
        public ACAccessNav<Facility> AccessBookingFacility
        {
            get
            {
                if (_AccessBookingFacility == null && ACType != null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQuery(null, Const.QueryPrefix + "BookingFacility", ACType.ACIdentifier);
                    _AccessBookingFacility = navACQueryDefinition.NewAccessNav<Facility>("BookingFacility", this);
                    _AccessBookingFacility.AutoSaveOnNavigation = false;
                    RefreshFilterFacilityAccess();
                }
                return _AccessBookingFacility;
            }
        }

        private List<ACFilterItem> AccessBookingFacilityDefaultFilter_Material
        {
            get
            {
                return new List<ACFilterItem>()
                {
                    new ACFilterItem(Global.FilterTypes.filter, "MDFacilityType\\MDFacilityTypeIndex", Global.LogicalOperators.equal, Global.Operators.and, ((short)FacilityTypesEnum.StorageBinContainer).ToString(), true),
                    new ACFilterItem(Global.FilterTypes.parenthesisOpen, null, Global.LogicalOperators.none, Global.Operators.and, null, true),
                    new ACFilterItem(Global.FilterTypes.filter, "Material\\MaterialNo", Global.LogicalOperators.equal, Global.Operators.or, "", true),
                    new ACFilterItem(Global.FilterTypes.filter, "Material\\MaterialNo", Global.LogicalOperators.equal, Global.Operators.or, "", true),
                    new ACFilterItem(Global.FilterTypes.parenthesisClose, null, Global.LogicalOperators.none, Global.Operators.and, null, true)
                };
            }
        }

        private List<ACFilterItem> AccessBookingFacilityDefaultFilter_StorageBin
        {
            get
            {
                return new List<ACFilterItem>()
                {
                    new ACFilterItem(Global.FilterTypes.filter, "MDFacilityType\\MDFacilityTypeIndex", Global.LogicalOperators.equal, Global.Operators.and, ((short)FacilityTypesEnum.StorageBin).ToString(), true)
                };
            }
        }

        private List<ACSortItem> AccessBookingFacilityDefaultSort
        {
            get
            {
                return new List<ACSortItem>()
                {
                    new ACSortItem("FacilityNo", Global.SortDirections.ascending, true),
                };
            }
        }


        [ACPropertyList(630, "BookingFacility", Description = "List of facilities (storage bins/containers) offered as booking target, sorted by facility number.")]
        public IList<Facility> BookingFacilityList
        {
            get
            {
                if (AccessBookingFacility == null)
                    return null;
                return AccessBookingFacility.NavList;
            }
        }

        private void RefreshFilterFacilityAccess()
        {
            if (AccessBookingFacility == null || CurrentFacilityPreBooking == null || FacilityPreBookingList == null || !FacilityPreBookingList.Any())
                return;

            if (BookingFilterMaterial)
            {
                AccessBookingFacility.NavACQueryDefinition.CheckAndReplaceColumnsIfDifferent(AccessBookingFacilityDefaultFilter_Material, AccessBookingFacilityDefaultSort);
                var acFilter = AccessBookingFacility.NavACQueryDefinition.ACFilterColumns.Where(c => c.ACIdentifier == "Material\\MaterialNo").FirstOrDefault();
                if (acFilter != null)
                    acFilter.SearchWord = CurrentDeliveryNotePos.Material.MaterialNo;
                var acFilter2 = AccessBookingFacility.NavACQueryDefinition.ACFilterColumns.Where(c => c.ACIdentifier == "Material\\MaterialNo" && c != acFilter).FirstOrDefault();
                if (acFilter2 != null)
                    acFilter2.SearchWord = CurrentDeliveryNotePos.Material.Material1_ProductionMaterial != null ? CurrentDeliveryNotePos.Material.Material1_ProductionMaterial.MaterialNo : "";
            }
            else
            {
                AccessBookingFacility.NavACQueryDefinition.CheckAndReplaceColumnsIfDifferent(AccessBookingFacilityDefaultFilter_StorageBin, AccessBookingFacilityDefaultSort);
            }
            AccessBookingFacility.NavSearch(this.DatabaseApp);
        }


        [ACPropertyList(618, "FacilityLots", Description = "Bookable facility lots for the current position (plus lots already used in the pre-bookings/bookings).")]
        public IEnumerable<FacilityLot> BookableFacilityLots
        {
            get
            {
                if (AccessBookingFacilityLot == null)
                    return null;

                return AccessBookingFacilityLot.NavList;
            }
        }

        ACAccessNav<FacilityLot> _AccessBookingFacilityLot;
        [ACPropertyAccess(613, "FacilityLots", Description = "Access to the bookable facility lots (limited to 20 results).")]
        public ACAccessNav<FacilityLot> AccessBookingFacilityLot
        {
            get
            {
                if (_AccessBookingFacilityLot == null && ACType != null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQuery(null, Const.QueryPrefix + "BookingFacilityLot", ACType.ACIdentifier);
                    navACQueryDefinition.TakeCount = 20;
                    _AccessBookingFacilityLot = navACQueryDefinition.NewAccessNav<FacilityLot>("BookingFacilityLot", this);
                    _AccessBookingFacilityLot.AutoSaveOnNavigation = false;
                    _AccessBookingFacilityLot.NavSearchExecuted += _AccessBookingFacilityLot_NavSearchExecuted;
                    RefreshFilterFacilityLotAccess(_AccessBookingFacilityLot);
                }
                return _AccessBookingFacilityLot;
            }
        }

        private void _AccessBookingFacilityLot_NavSearchExecuted(object sender, IList<FacilityLot> result)
        {
            List<FacilityLot> bookableFacilityLots = null;
            if (FacilityPreBookingList != null && FacilityPreBookingList.Any())
                bookableFacilityLots = FacilityPreBookingList.Where(c => c.InwardFacilityLot != null).Select(c => c.InwardFacilityLot).Distinct().ToList();

            if (FacilityBookingList != null && FacilityBookingList.Any())
            {
                var query2 = FacilityBookingList.Where(c => c.InwardFacilityLot != null).Select(c => c.InwardFacilityLot).Distinct();
                if (bookableFacilityLots == null)
                    bookableFacilityLots = query2.ToList();
                else
                {
                    var query3 = bookableFacilityLots.Union(query2);
                    if ((query3 != null) && (query3.Any()))
                        bookableFacilityLots = query3.ToList();
                }
            }

            if (bookableFacilityLots != null && bookableFacilityLots.Any())
            {
                foreach (var lot in bookableFacilityLots)
                {
                    result.Insert(0, lot);
                }
            }
        }

        private List<ACFilterItem> AccessBookingFacilityLotDefaultFilter
        {
            get
            {
                return new List<ACFilterItem>()
                {
                    new ACFilterItem(Global.FilterTypes.filter, "LotNo", Global.LogicalOperators.equal, Global.Operators.or, "", true),
                    new ACFilterItem(Global.FilterTypes.filter, "Material\\MaterialNo", Global.LogicalOperators.equal, Global.Operators.or, "", true),
                };
            }
        }

        private List<ACSortItem> AccessBookingFacilityLotDefaultSort
        {
            get
            {
                return new List<ACSortItem>()
                {
                    new ACSortItem("LotNo", Global.SortDirections.ascending, true),
                };
            }
        }


        private void RefreshFilterFacilityLotAccess(ACAccessNav<FacilityLot> accessNavLot)
        {
            if (accessNavLot == null
                || accessNavLot.NavACQueryDefinition == null
                || CurrentDeliveryNotePos == null)
                return;
            accessNavLot.NavACQueryDefinition.CheckAndReplaceColumnsIfDifferent(AccessBookingFacilityLotDefaultFilter, AccessBookingFacilityLotDefaultSort);

            var acFilter = accessNavLot.NavACQueryDefinition.ACFilterColumns.Where(c => c.ACIdentifier == "Material\\MaterialNo").FirstOrDefault();
            if (acFilter != null && CurrentDeliveryNotePos.Material != null)
                acFilter.SearchWord = CurrentDeliveryNotePos.Material.MaterialNo;

            accessNavLot.NavSearch(this.DatabaseApp);
        }

        #endregion

        #region  FacilityPreBooking -> Available quants

        private Material _QuantDialogMaterial;


        private FacilityCharge _SelectedPreBookingAvailableQuants;
        /// <summary>
        /// Selected property for FacilityCharge
        /// </summary>
        /// <value>The selected PreBookingAvailableQuants</value>
        [ACPropertySelected(500, "PropertyGroupName", "en{'Available quant'}de{'Verfügbares Quant'}", Description = "The quant (FacilityCharge) selected in the 'Choose quant' dialog; OK assigns it to the booking parameters.")]
        public FacilityCharge SelectedPreBookingAvailableQuants
        {
            get
            {
                return _SelectedPreBookingAvailableQuants;
            }
            set
            {
                if (_SelectedPreBookingAvailableQuants != value)
                {
                    _SelectedPreBookingAvailableQuants = value;
                    OnPropertyChanged("SelectedPreBookingAvailableQuants");
                }
            }
        }


        private List<FacilityCharge> _PreBookingAvailableQuantsList;
        /// <summary>
        /// List property for FacilityCharge
        /// </summary>
        /// <value>The PreBookingAvailableQuants list</value>
        [ACPropertyList(501, "PropertyGroupName", Description = "Available quants (FacilityCharge) of the position material, ordered by expiration and filling date.")]
        public List<FacilityCharge> PreBookingAvailableQuantsList
        {
            get
            {
                if (_PreBookingAvailableQuantsList == null)
                    _PreBookingAvailableQuantsList = LoadPreBookingAvailableQuantsList();
                return _PreBookingAvailableQuantsList;
            }
        }

        private List<FacilityCharge> LoadPreBookingAvailableQuantsList()
        {
            if (_QuantDialogMaterial == null)
                return new List<FacilityCharge>();
            return
                DatabaseApp.FacilityCharge
                .Include(c => c.FacilityLot)
                .Include(c => c.Material)
                .Include(c => c.MDUnit)
                .Include(c => c.Facility)
                .Where(c => c.MaterialID == _QuantDialogMaterial.MaterialID && !c.NotAvailable)
                .OrderBy(c => c.ExpirationDate)
                .ThenBy(c => c.FillingDate)
                .Take(Root.Environment.AccessDefaultTakeCount)
                .ToList();
        }

        private void LoadPreBookingAvailableQuants()
        {
            _PreBookingAvailableQuantsList = null;
            OnPropertyChanged("PreBookingAvailableQuantsList");
        }


        #endregion

        #region FacilityBooking
        FacilityBooking _CurrentFacilityBooking;
        [ACPropertyCurrent(632, FacilityBooking.ClassName, Description = "The currently selected posted booking (FacilityBooking) of the position.")]
        public FacilityBooking CurrentFacilityBooking
        {
            get
            {
                return _CurrentFacilityBooking;
            }
            set
            {
                _CurrentFacilityBooking = value;
                OnPropertyChanged("CurrentFacilityBooking");
            }
        }

        /// <summary>
        /// Gets the in order pos list.
        /// </summary>
        /// <value>The in order pos list.</value>
        [ACPropertyList(633, FacilityBooking.ClassName, Description = "All posted bookings of the purchase order position of the current delivery note position, ordered by booking number.")]
        public IEnumerable<FacilityBooking> FacilityBookingList
        {
            get
            {
                if ((CurrentDeliveryNotePos == null) || (CurrentDeliveryNotePos.InOrderPos == null))
                    return null;
                return CurrentDeliveryNotePos.InOrderPos.FacilityBooking_InOrderPos.OrderBy(c => c.FacilityBookingNo).ToList();
            }
        }

        FacilityBooking _SelectedFacilityBooking;
        [ACPropertySelected(634, FacilityBooking.ClassName, Description = "The booking selected in the booking history list; setting it also sets CurrentFacilityBooking.")]
        public FacilityBooking SelectedFacilityBooking
        {
            get
            {
                return _SelectedFacilityBooking;
            }
            set
            {
                _SelectedFacilityBooking = value;
                OnPropertyChanged("SelectedFacilityBooking");
                CurrentFacilityBooking = value;
                OnPropertyChanged("FacilityBookingChargeList");
            }
        }
        #endregion

        #region FacilityBookingCharge

        [ACPropertyList(635, "FacilityBookingCharge", Description = "Booking charge lines (FacilityBookingCharge) of the selected booking.")]
        public IEnumerable<FacilityBookingCharge> FacilityBookingChargeList
        {
            get
            {
                if (CurrentFacilityBooking != null)
                {
                    CurrentFacilityBooking.FacilityBookingCharge_FacilityBooking.AutoRefresh(CurrentFacilityBooking.FacilityBookingCharge_FacilityBookingReference, CurrentFacilityBooking);
                    return CurrentFacilityBooking.FacilityBookingCharge_FacilityBooking.OrderBy(c => c.FacilityBookingChargeNo).ToList();
                }
                return null;
            }
        }

        private FacilityBookingCharge _SelectedFacilityBookingCharge;
        [ACPropertySelected(636, "FacilityBookingCharge", Description = "The booking charge line selected in the booking history.")]
        public FacilityBookingCharge SelectedFacilityBookingCharge
        {
            get
            {
                return _SelectedFacilityBookingCharge;
            }
            set
            {
                _SelectedFacilityBookingCharge = value;
            }
        }

        #endregion

        #region Local Properties

        protected ACMethodBooking BookParamInwardMovementClone
        {
            get
            {
                return InDeliveryNoteManager.BookParamInwardMovementClone(ACFacilityManager, this.DatabaseApp);
            }
        }

        protected ACMethodBooking BookParamInCancelClone
        {
            get
            {
                return InDeliveryNoteManager.BookParamInCancelClone(ACFacilityManager, this.DatabaseApp);
            }
        }

        protected List<InOrderPos> _UnSavedUnAssignedInOrderPos = new List<InOrderPos>();
        protected List<InOrderPos> _UnSavedAssignedPickingInOrderPos = new List<InOrderPos>();

        Nullable<double> _PartialQuantity;
        [ACPropertyInfo(637, "", "en{'Partial Quantity'}de{'Teilmenge'}", Description = "Optional partial quantity used by AssignInOrderPos to assign only part of the open purchase order position quantity.")]
        public Nullable<double> PartialQuantity
        {
            get
            {
                return _PartialQuantity;
            }
            set
            {
                _PartialQuantity = value;
                OnPropertyChanged("PartialQuantity");
            }
        }

        private string _BookingFacilityLotNo;
        public string BookingFacilityLotNo
        {
            get
            {
                return _BookingFacilityLotNo;
            }
            set
            {
                _BookingFacilityLotNo = value;
                OnPropertyChanged("BookingFacilityLotNo");
            }
        }

        #endregion

        #region Message

        private MsgWithDetails _BSOMsg = new MsgWithDetails();
        [ACPropertyInfo(638, "Message", Description = "Current validation/message state of the booking parameters (shown in the message area of the booking tab).")]
        public MsgWithDetails BSOMsg
        {
            get
            {
                return _BSOMsg;
            }
            set
            {
                _BSOMsg = value;
                OnPropertyChanged("BSOMsg");
            }
        }

        #endregion

        #endregion

        #region BSO->ACMethod

        #region BSO->ACMethod->ControlMode
        /// <summary>Called inside the GetControlModes-Method to get the Global.ControlModes from derivations.
        /// This method should be overriden in the derivations to dynmically control the presentation mode depending on the current value which is bound via VBContent</summary>
        /// <param name="vbControl">A WPF-Control that implements IVBContent</param>
        /// <returns>ControlModesInfo</returns>
        public override Global.ControlModes OnGetControlModes(IVBContent vbControl)
        {
            if (vbControl == null)
                return base.OnGetControlModes(vbControl);

            Global.ControlModes result = base.OnGetControlModes(vbControl);
            if (result < Global.ControlModes.Enabled)
                return result;
            switch (vbControl.VBContent)
            {
                case "CurrentACMethodBooking\\InwardFacilityLot":
                    {
                        if (CurrentACMethodBooking != null && CurrentDeliveryNotePos != null)
                        {
                            if (CurrentDeliveryNotePos.Material == null
                                || !CurrentDeliveryNotePos.Material.IsLotManaged)
                                return Global.ControlModes.Disabled;
                        }
                        break;
                    }
            }

            if (!String.IsNullOrEmpty(vbControl.VBContent) && vbControl.VBContent.StartsWith("CurrentACMethodBooking"))
            {
                if (CurrentACMethodBooking == null)
                    return Global.ControlModes.Disabled;
                int pos = vbControl.VBContent.IndexOf('\\');
                if (pos > 0)
                {
                    string methodId = vbControl.VBContent.Substring(0, pos);
                    string acValueId = vbControl.VBContent.Substring(pos + 1);
                    if (!String.IsNullOrEmpty(methodId) && !String.IsNullOrEmpty(acValueId))
                    {
                        ACMethodBooking acMethod = ACUrlCommand(methodId) as ACMethodBooking;
                        if (acMethod != null)
                        {
                            Global.ControlModesInfo subResult = acMethod.OnGetControlModes(vbControl, acValueId);
                            if (subResult.Mode != result)
                            {
                                result = subResult.Mode;
                            }
                        }
                    }
                }
            }

            return result;
        }
        #endregion

        #region BSO->ACMethod->DeliveryNote

        #region BSO -> ACMethod -> DeliveryNote -> Search

        /// <summary>
        /// Loads this instance.
        /// </summary>
        [ACMethodInteraction(DeliveryNote.ClassName, "en{'Load'}de{'Laden'}", (short)MISort.Load, false, "SelectedDeliveryNote", Global.ACKinds.MSMethodPrePost, Description = "Reloads the selected delivery note with all positions from the database (e.g. after another user has changed it).")]
        public void Load(bool requery = false)
        {
            if (!PreExecute("Load"))
                return;
            if (SelectedDeliveryNote != null && requery)
                SelectedDeliveryNote.DeliveryNotePos_DeliveryNote.AutoLoad(SelectedDeliveryNote.DeliveryNotePos_DeliveryNoteReference, SelectedDeliveryNote);
            LoadEntity<DeliveryNote>(requery, () => SelectedDeliveryNote, () => CurrentDeliveryNote, c => CurrentDeliveryNote = c,
                        DatabaseApp.DeliveryNote
                        .Include(c => c.DeliveryNotePos_DeliveryNote)
                        .Include("DeliveryNotePos_DeliveryNote.InOrderPos.FacilityBooking_InOrderPos")
                        .Where(c => c.DeliveryNoteID == SelectedDeliveryNote.DeliveryNoteID));
            OnPropertyChanged("SelectedDeliveryNote");
            if (requery)
                OnPropertyChanged("SetupCurrentDeliveryNotePos");
            PostExecute("Load");
        }

        /// <summary>
        /// Determines whether [is enabled load].
        /// </summary>
        /// <returns><c>true</c> if [is enabled load]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledLoad()
        {
            return SelectedDeliveryNote != null;
        }


        /// <summary>
        /// Searches the delivery note.
        /// </summary>
        [ACMethodCommand(DeliveryNote.ClassName, "en{'Search'}de{'Suchen'}", (short)MISort.Search, Description = "Executes the delivery note search with the current filters (search word, delivery state, comment) and fills DeliveryNoteList.")]
        public void Search()
        {
            if (AccessPrimary == null)
                return;
            AccessPrimary.NavSearch(DatabaseApp);
            OnPropertyChanged("DeliveryNoteList");
            RefreshInOrderPosList();
            //Load();
        }

        /// <summary>
        /// Its invoked from a WPF-Itemscontrol that wants to refresh its CollectionView because the user has changed the LINQ-Expressiontree in the ACQueryDefinition-Property of IAccess. 
        /// The BSO should execute the query on the database first, to get the new results for refreshing the CollectionView of the control.
        /// If the bso don't want to handle this request or manipulate the ACQueryDefinition it returns false. The WPF-control invokes then the IAccess.NavSearch()-Method itself.  
        /// </summary>
        /// <param name="acAccess">Reference to IAccess that contains the changed query (Property NavACQueryDefinition)</param>
        /// <returns>True if the bso has handled this request and queried the database context. Otherwise it returns false.</returns>
        public override bool ExecuteNavSearch(IAccess acAccess)
        {
            if (acAccess == _AccessInOrderPos)
            {
                _AccessInOrderPos.NavSearch(this.DatabaseApp);
                OnPropertyChanged("InOrderPosList");
                return true;
            }
            else if (acAccess == _AccessBookingFacility)
            {
                _AccessBookingFacility.NavSearch(this.DatabaseApp);
                OnPropertyChanged("BookingFacilityList");
                return true;
            }
            return base.ExecuteNavSearch(acAccess);
        }

        #endregion

        #region BSO-> ACMethod -> DeliveryNote -> Manipulate(Edit, Delete, Delivered etc)

        /// <summary>
        /// Saves this instance.
        /// </summary>
        [ACMethodCommand(DeliveryNote.ClassName, "en{'Save'}de{'Speichern'}", (short)MISort.Save, false, Global.ACKinds.MSMethodPrePost, Description = "Saves all changes of the current delivery note and its positions to the database and recalculates the delivery states of the assigned order positions.")]
        public async Task Save()
        {
            await OnSave();
        }

        /// <summary>
        /// Determines whether [is enabled save].
        /// </summary>
        /// <returns><c>true</c> if [is enabled save]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledSave()
        {
            return OnIsEnabledSave();
        }

        protected override Msg OnPreSave()
        {
            if (DeliveryNotePosList != null)
            {
                foreach (var dpos in DeliveryNotePosList.ToArray())
                {
                    if (dpos.InOrderPos != null)
                    {
                        dpos.InOrderPos.TopParentInOrderPos.RecalcDeliveryStates();
                    }
                }
            }
            return base.OnPreSave();
        }

        protected override void OnPostSave()
        {
            _UnSavedUnAssignedInOrderPos = new List<InOrderPos>();
            _UnSavedAssignedPickingInOrderPos = new List<InOrderPos>();
            RefreshInOrderPosList();
        }

        /// <summary>
        /// Undoes the save.
        /// </summary>
        [ACMethodCommand(DeliveryNote.ClassName, "en{'Undo'}de{'Nicht speichern'}", (short)MISort.UndoSave, false, Global.ACKinds.MSMethodPrePost, Description = "Discards all unsaved changes of the current delivery note and reloads the saved state.")]
        public void UndoSave()
        {
            OnUndoSave();
        }

        /// <summary>
        /// Determines whether [is enabled undo save].
        /// </summary>
        /// <returns><c>true</c> if [is enabled undo save]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledUndoSave()
        {
            return OnIsEnabledUndoSave();
        }

        protected override void OnPostUndoSave()
        {
            _UnSavedUnAssignedInOrderPos = new List<InOrderPos>();
            _UnSavedAssignedPickingInOrderPos = new List<InOrderPos>();
            RefreshInOrderPosList();
            if (CurrentDeliveryNote != null && CurrentDeliveryNote.EntityState != EntityState.Added && CurrentDeliveryNote.EntityState != EntityState.Detached)
                CurrentDeliveryNote.DeliveryNotePos_DeliveryNote.AutoLoad(CurrentDeliveryNote.DeliveryNotePos_DeliveryNoteReference, CurrentDeliveryNote);
            OnPropertyChanged("DeliveryNotePosList");
            base.OnPostUndoSave();
        }


        /// <summary>
        /// News this instance.
        /// </summary>
        [ACMethodInteraction(DeliveryNote.ClassName, Const.New, (short)MISort.New, true, "SelectedDeliveryNote", Global.ACKinds.MSMethodPrePost, Description = "Creates a new delivery note of type Receipt with a new delivery note number and makes it the current delivery note.")]
        public void New()
        {
            if (!PreExecute("New")) return;
            string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(DeliveryNote), DeliveryNote.NoColumnName, DeliveryNote.FormatNewNo, this);
            CurrentDeliveryNote = DeliveryNote.NewACObject(DatabaseApp, null, secondaryKey);
            CurrentDeliveryNote.DeliveryNoteType = GlobalApp.DeliveryNoteType.Receipt;
            DatabaseApp.DeliveryNote.Add(CurrentDeliveryNote);
            SelectedDeliveryNote = CurrentDeliveryNote;
            if (AccessPrimary != null)
                AccessPrimary.NavList.Add(CurrentDeliveryNote);
            ACState = Const.SMNew;
            PostExecute("New");
        }

        /// <summary>
        /// Determines whether [is enabled new delivery note].
        /// </summary>
        /// <returns><c>true</c> if [is enabled new delivery note]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledNew()
        {
            return true;
        }

        /// <summary>
        /// Deletes this instance.
        /// </summary>
        [ACMethodInteraction(DeliveryNote.ClassName, Const.Delete, (short)MISort.Delete, true, "CurrentDeliveryNote", Global.ACKinds.MSMethodPrePost, Description = "Deletes the current delivery note (only if no foreign key references exist) and refreshes the list.")]
        public void Delete()
        {
            if (!PreExecute("Delete")) return;
            Msg msg = CurrentDeliveryNote.DeleteACObject(DatabaseApp, true);
            if (msg != null)
            {
                Messages.MsgAsync(msg);
                return;
            }
            if (AccessPrimary == null) return; AccessPrimary.NavList.Remove(CurrentDeliveryNote);
            SelectedDeliveryNote = AccessPrimary.NavList.FirstOrDefault();
            Load();
            PostExecute("Delete");
        }

        /// <summary>
        /// Determines whether [is enabled delete delivery note].
        /// </summary>
        /// <returns><c>true</c> if [is enabled delete delivery note]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledDelete()
        {
            return true;
        }

        /// <summary>
        /// Deliveries the note ready.
        /// </summary>
        [ACMethodInteraction(DeliveryNote.ClassName, "en{'Ready'}de{'Fertig'}", 600, false, "", Global.ACKinds.MSMethodPrePost, Description = "Moves the delivery note from Created to In Process.")]
        public void DeliveryNoteReady()
        {
            if (!IsEnabledDeliveryNoteReady())
                return;
            if (!PreExecute("DeliveryNoteReady"))
                return;
            MDDelivNoteState state = DatabaseApp.MDDelivNoteState
                .FirstOrDefault(c => c.MDDelivNoteStateIndex == (short)MDDelivNoteState.DelivNoteStates.InProcess);
            if (state != null)
            {
                CurrentDeliveryNote.MDDelivNoteState = state;
                ACSaveChanges();
                OnPropertyChanged(nameof(CurrentDeliveryNote));
            }
            PostExecute("DeliveryNoteReady");
        }

        /// <summary>
        /// Determines whether [is enabled delivery note ready].
        /// </summary>
        /// <returns><c>true</c> if [is enabled delivery note ready]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledDeliveryNoteReady()
        {
            return CurrentDeliveryNote != null
                && CurrentDeliveryNote.MDDelivNoteState != null
                && CurrentDeliveryNote.MDDelivNoteState.DelivNoteState == MDDelivNoteState.DelivNoteStates.Created;
        }

        /// <summary>
        /// Marks the delivery note as delivered by completing it.
        /// </summary>
        [ACMethodCommand(DeliveryNote.ClassName, "en{'Set Delivered'}de{'Geliefert setzen'}", 601, true, Global.ACKinds.MSMethodPrePost, Description = "Completes the delivery note (same as Finish), which sets its state to Completed and completes its order positions.")]
        public void Delivered()
        {
            if (!IsEnabledDelivered())
                return;
            if (!PreExecute("Delivered"))
                return;
            CompleteInDeliveryNote();
            PostExecute("Delivered");
        }

        /// <summary>
        /// Determines whether [is enabled delivered].
        /// </summary>
        /// <returns><c>true</c> if [is enabled delivered]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledDelivered()
        {
            return IsEnabledCompleteInDeliveryNote();
        }

        [ACMethodCommand(DeliveryNote.ClassName, "en{'Cancel Delivery Note'}de{'Storniere Lieferschein'}", (short)MISort.Cancel, Description = "Cancels the delivery note: cancels the pre-bookings, posts the cancellation bookings for every position and sets the state to Cancelled when all assigned positions are cancelled.")]
        public async Task CancelDelivery()
        {
            if (!PreExecute(nameof(CancelDelivery)))
                return;
            if (!IsEnabledCancelDelivery())
                return;
            var result = InDeliveryNoteManager.CancelFacilityPreBooking(ACFacilityManager, DatabaseApp, CurrentDeliveryNote);
            if (result != null && result.Any())
            {
                foreach (DeliveryNotePos deliveryNotePos in DeliveryNotePosList.ToList())
                {
                    SelectedDeliveryNotePos = deliveryNotePos;
                    if (CurrentDeliveryNotePos == deliveryNotePos)
                    {
                        await BookAllACMethodBookings();
                    }
                }
                int countCancelled = 0;
                int countAssigned = 0;
                foreach (DeliveryNotePos deliveryNotePos in DeliveryNotePosList.ToList())
                {
                    if (deliveryNotePos.InOrderPos != null)
                        countAssigned++;
                    if ((deliveryNotePos.InOrderPos != null)
                        && (deliveryNotePos.InOrderPos.MDInOrderPosState.InOrderPosState == MDInOrderPosState.InOrderPosStates.Cancelled
                            || !deliveryNotePos.InOrderPos.FacilityBooking_InOrderPos.Any()))
                    {
                        countCancelled++;
                    }
                }
                if (countCancelled == countAssigned)
                {
                    MDDelivNoteState state = DatabaseApp.MDDelivNoteState.Where(c => c.MDDelivNoteStateIndex == (short)MDDelivNoteState.DelivNoteStates.Cancelled).FirstOrDefault();
                    if (state != null)
                    {
                        CurrentDeliveryNote.MDDelivNoteState = state;
                        await Save();
                    }
                }
                OnPropertyChanged(nameof(DeliveryNotePosList));
            }
            PostExecute(nameof(CancelDelivery));
        }

        public bool IsEnabledCancelDelivery()
        {
            if (CurrentDeliveryNote == null || CurrentDeliveryNote.MDDelivNoteState == null)
                return false;
            if (CurrentDeliveryNote.MDDelivNoteState.DelivNoteState == MDDelivNoteState.DelivNoteStates.Cancelled)
                return false;
            if (!DeliveryNotePosList.Any())
                return false;
            return true;
        }


        /// <summary>
        /// Source Property: CompleteInDeliveryNote
        /// </summary>
        [ACMethodCommand(nameof(CompleteInDeliveryNote), "en{'Finish'}de{'Beenden'}", 501, Description = "Finishes the delivery note: sets the delivery note state to Completed via the InDeliveryNoteManager.")]
        public virtual void CompleteInDeliveryNote()
        {
            if (!IsEnabledCompleteInDeliveryNote())
                return;
            InDeliveryNoteManager.CompleteInDeliveryNote(DatabaseApp, CurrentDeliveryNote);
            OnPropertyChanged(nameof(CurrentDeliveryNote));
            ACSaveChanges();
            CurrentDeliveryNote.AutoRefresh();
            OnPropertyChanged(nameof(CurrentDeliveryNote));
        }

        public bool IsEnabledCompleteInDeliveryNote()
        {
            return CurrentDeliveryNote != null
                && CurrentDeliveryNote.MDDelivNoteState != null
                && CurrentDeliveryNote.MDDelivNoteState.MDDelivNoteStateIndex < (short)MDDelivNoteState.DelivNoteStates.Completed;
        }


        #endregion

        #endregion

        #region BSO -> ACMethod -> DeliveryNotePos

        [ACMethodInteraction(DeliveryNote.ClassName, "en{'Filter'}de{'Filter'}", 602, false, Description = "Opens the query filter dialog for the open order lines list and refreshes the list afterwards.")]
        public async Task<bool> FilterDialogInOrderPos()
        {
            bool result = await AccessInOrderPos.ShowACQueryDialog();
            if (result)
            {
                RefreshInOrderPosList();
            }
            return result;
        }

        #region BSO -> ACMethod -> DeliveryNotePos -> Assign / Unassign

        /// <summary>
        /// Assigns the in order pos.
        /// </summary>
        [ACMethodCommand(DeliveryNote.ClassName, "en{'Assign'}de{'Zuordnen'}", 603, true, Global.ACKinds.MSMethodPrePost, Description = "Assigns the selected open purchase order position (CurrentInOrderPos) to the current delivery note, creating a new delivery note position; uses PartialQuantity if set.")]
        public virtual void AssignInOrderPos()
        {
            if (!PreExecute("AssignInOrderPos"))
                return;

            if (!IsEnabledAssignInOrderPos())
                return;
            List<object> resultNewEntities = new List<object>();
            try
            {

                Msg result = InDeliveryNoteManager.AssignInOrderPos(CurrentInOrderPos, CurrentDeliveryNote, PartialQuantity, DatabaseApp, ACFacilityManager, resultNewEntities);
                if (result != null)
                {
                    Messages.MsgAsync(result);
                    return;
                }
            }
            catch (Exception e)
            {
                string msg = e.Message;
                if (e.InnerException != null && e.InnerException.Message != null)
                    msg += " Inner:" + e.InnerException.Message;

                Messages.LogException("BSOInDeliveryNote", "AssignInOrderPos", msg);

                return;
            }

            if (_UnSavedUnAssignedInOrderPos.Contains(CurrentInOrderPos))
                _UnSavedUnAssignedInOrderPos.Remove(CurrentInOrderPos);
            OnPropertyChanged("DeliveryNotePosList");

            RefreshInOrderPosList();
            PartialQuantity = null;
            foreach (object item in resultNewEntities)
            {
                if (item is DeliveryNotePos)
                {
                    SelectedDeliveryNotePos = item as DeliveryNotePos;
                    break;
                }
            }
            PostExecute("AssignInOrderPos");
        }

        /// <summary>
        /// Determines whether [is enabled assign in order pos].
        /// </summary>
        /// <returns><c>true</c> if [is enabled assign in order pos]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledAssignInOrderPos()
        {
            if (CurrentInOrderPos == null)
                return false;
            return true;
        }

        /// <summary>
        /// Unassigns the in order pos.
        /// </summary>
        [ACMethodCommand(DeliveryNote.ClassName, "en{'Remove'}de{'Entfernen'}", 604, true, Global.ACKinds.MSMethodPrePost, Description = "Removes the assignment of the current delivery note position (unassigns its purchase order position) and refreshes the lists.")]
        public void UnassignInOrderPos()
        {
            if (!IsEnabledUnassignInOrderPos())
                return;

            InOrderPos parentInOrderPos = null;
            InOrderPos currentInOrderPos = CurrentDeliveryNotePos.InOrderPos;
            parentInOrderPos = CurrentDeliveryNotePos.InOrderPos.InOrderPos1_ParentInOrderPos;

            Msg result = null;
            try
            {
                result = InDeliveryNoteManager.UnassignInOrderPos(CurrentDeliveryNotePos, DatabaseApp);
                if (result != null)
                {
                    Messages.MsgAsync(result);
                    return;
                }
            }
            catch (Exception e)
            {
                string msg = e.Message;
                if (e.InnerException != null && e.InnerException.Message != null)
                    msg += " Inner:" + e.InnerException.Message;

                Messages.LogException("BSOInDeliveryNote", "UnassignInOrderPos", msg);
                return;
            }

            if (result == null && parentInOrderPos != null)
            {
                if (!_UnSavedUnAssignedInOrderPos.Contains(parentInOrderPos))
                    _UnSavedUnAssignedInOrderPos.Add(parentInOrderPos);
            }

            if (_UnSavedAssignedPickingInOrderPos.Contains(currentInOrderPos))
            {
                _UnSavedAssignedPickingInOrderPos.Remove(currentInOrderPos);
                OnPropertyChanged("InOrderPosFromPickingList");
            }

            OnPropertyChanged("DeliveryNotePosList");
            RefreshInOrderPosList();
            PartialQuantity = null;
            PostExecute("UnassignInOrderPos");
        }

        /// <summary>
        /// Determines whether [is enabled unassign in order pos].
        /// </summary>
        /// <returns><c>true</c> if [is enabled unassign in order pos]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledUnassignInOrderPos()
        {
            if (CurrentDeliveryNotePos == null)
                return false;
            return true;
        }

        #endregion

        #region BSO -> ACMethod -> DeliveryNotePos -> LabOrder

        [ACMethodInteraction("Dialog", "en{'New Lab Order'}de{'Neuer Laborauftrag'}", 605, false, "CreateNewLabOrderFromInOrder", Global.ACKinds.MSMethodPrePost, Description = "Saves and opens the lab order dialog to create a new lab order for the selected delivery note position (only if none exists yet).")]
        public virtual async Task CreateNewLabOrderFromInOrder()
        {
            await Save();
            if (this.DatabaseApp.IsChanged || SelectedDeliveryNotePos == null)
                return;
            ACComponent childBSO = ACUrlCommand("?LabOrderDialog") as ACComponent;
            if (childBSO == null)
                childBSO = StartComponent("LabOrderDialog", null, new object[] { }) as ACComponent;
            if (childBSO == null)
                return;
            var asyncCall = childBSO.ACUrlCommand("!" + nameof(BSOLabOrder.NewLabOrderDialog), SelectedDeliveryNotePos, null, null, null, null) as Task<VBDialogResult>;
            await asyncCall;
            await childBSO.Stop();
        }

        public bool IsEnabledCreateNewLabOrderFromInOrder()
        {
            if (SelectedDeliveryNotePos != null)
            {
                if (SelectedDeliveryNotePos.InOrderPos.LabOrder_InOrderPos.Any())
                    return false;
            }

            return true;
        }

        [ACMethodInfo("Dialog", "en{'Lab Report'}de{'Laborbericht'}", 606, Description = "Opens the lab order view dialog for the lab order of the selected delivery note position.")]
        public async Task ShowLabOrderFromInOrder()
        {
            if (this.DatabaseApp.IsChanged || SelectedDeliveryNotePos == null)
                return;
            ACComponent childBSO = ACUrlCommand("?LabOrderDialog") as ACComponent;
            if (childBSO == null)
                childBSO = StartComponent("LabOrderDialog", null, new object[] { }) as ACComponent;
            if (childBSO == null)
                return;
            var asyncCall = childBSO.ACUrlCommand("!" + nameof(BSOLabOrder.ShowLabOrderViewDialog), SelectedDeliveryNotePos.InOrderPos, null, null, null, null, null, true, null) as Task;
            await asyncCall;
            await childBSO.Stop();
        }

        public bool IsEnabledShowLabOrderFromInOrder()
        {
            if (SelectedDeliveryNotePos != null)
            {
                if (!SelectedDeliveryNotePos.InOrderPos.LabOrder_InOrderPos.Any())
                    return false;
            }

            return true;
        }

        #endregion

        #endregion

        #region Picking

        [ACMethodCommand(DeliveryNote.ClassName, "en{'Assign'}de{'Zuordnen'}", 607, true, Global.ACKinds.MSMethodPrePost, Description = "Assigns the selected picking position (CurrentInOrderPosFromPicking) to the current delivery note, creating a new delivery note position.")]
        public void AssignPicking()
        {
            if (!PreExecute("AssignPicking"))
                return;

            try
            {
                List<object> resultNewEntities = new List<object>();
                Msg result = InDeliveryNoteManager.NewDeliveryNotePos(CurrentInOrderPosFromPicking, CurrentDeliveryNote, DatabaseApp, resultNewEntities);
                if (result != null)
                {
                    Messages.MsgAsync(result);
                    return;
                }
            }
            catch (Exception e)
            {
                string msg = e.Message;
                if (e.InnerException != null && e.InnerException.Message != null)
                    msg += " Inner:" + e.InnerException.Message;

                Messages.LogException("BSOVisitorVoucher", "AssignDeliveryNote", msg);

                return;
            }

            if (!_UnSavedAssignedPickingInOrderPos.Contains(CurrentInOrderPosFromPicking))
                _UnSavedAssignedPickingInOrderPos.Add(CurrentInOrderPosFromPicking);
            OnPropertyChanged("InOrderPosFromPickingList");
            RefreshInOrderPosList();
            PartialQuantity = null;

            PostExecute("AssignPicking");
        }

        /// <summary>
        /// Determines whether [is enabled assign in order pos].
        /// </summary>
        /// <returns><c>true</c> if [is enabled assign in order pos]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledAssignPicking()
        {
            if (this.CurrentInOrderPosFromPicking == null || CurrentDeliveryNote == null)
                return false;
            return true;
        }

        [ACMethodInfo("", "en{'Create or update picking'}de{'Kommissionierung erstellen oder aktualisieren'}", 9999, Description = "Creates or updates a picking order from the current delivery note, assigns the target facility to each picking position and completes the delivery note.")]
        public void CreateOrUpdatePicking()
        {
            ACPickingManager pickingManager = PickingManager;
            if (pickingManager == null)
            {
                Messages.ErrorAsync(this, "Der Kommissioniermanager ist nicht verfügbar!", true);
                return;
            }

            Picking picking = null;
            Msg msg = pickingManager.CreateOrUpdatePickingFromInDeliveryNote(CurrentDeliveryNote, DatabaseApp, out picking);

            if (picking == null)
                return;

            if (msg != null)
            {
                Messages.MsgAsync(msg);
                return;
            }

            string facilityNo = OnGetFacilityNoForPicking(DatabaseApp, picking);
            if(!string.IsNullOrEmpty(facilityNo))
            {
                foreach (PickingPos pPos in picking.PickingPos_Picking)
                {
                    ProcessPickingPos(DatabaseApp, pPos, facilityNo);
                }

                CurrentDeliveryNote.MDDelivNoteState = DatabaseApp.MDDelivNoteState.FirstOrDefault(c => c.MDDelivNoteStateIndex == (short)MDDelivNoteState.DelivNoteStates.Completed);
            }

            ACSaveChanges();
        }

        public bool IsEnabledCreateOrUpdatePicking()
        {
            return CurrentDeliveryNote != null;
        }

        public virtual void ProcessPickingPos(DatabaseApp databaseApp, PickingPos pickingPos, string targetFacilityNo)
        {
            if (pickingPos.EntityState == EntityState.Added)
                pickingPos.MDDelivPosLoadState = MDDelivPosLoadState.DefaultMDDelivPosLoadState(databaseApp);

            pickingPos.ToFacility = databaseApp.Facility.FirstOrDefault(c => c.FacilityNo == targetFacilityNo);
        }

        public virtual string OnGetFacilityNoForPicking(DatabaseApp dbApp, Picking picking)
        {
            string facilityNo = null;

            Picking oldPicking = dbApp.Picking.Where(c => c.MDPickingType.MDPickingTypeIndex == (short)GlobalApp.PickingType.Issue
                                                       && c.PickingStateIndex >= (short)PickingStateEnum.Finished
                                                       && c.PickingPos_Picking.Any(x => x.ToFacilityID.HasValue)).FirstOrDefault();

            if (oldPicking != null)
            {
                PickingPos pPos = oldPicking.PickingPos_Picking.Where(c => c.ToFacilityID.HasValue).FirstOrDefault();
                if (pPos != null)
                {
                    facilityNo = pPos.ToFacility.FacilityNo;
                }
            }

            if (facilityNo == null)
            {
                facilityNo = dbApp.Facility.Where(c => c.MDFacilityType.MDFacilityTypeIndex == (short)FacilityTypesEnum.StorageBin).FirstOrDefault()?.FacilityNo;
            }

            return facilityNo;
        }

        [ACMethodCommand("", "en{'Show picking order'}de{'Kommissionierauftrag anzeigen'}", 9999, true, Description = "Opens the picking order that is linked to the positions of the current delivery note.")]
        public async Task ShowPickingOrder()
        {
            if (!CurrentDeliveryNote.DeliveryNotePos_DeliveryNote.Any())
                return;

            InOrderPos inOrderPos = CurrentDeliveryNote.DeliveryNotePos_DeliveryNote.Select(c => c.InOrderPos).Where(c => c.InOrderPos_ParentInOrderPos.Any()).FirstOrDefault();
            Picking picking = inOrderPos?.InOrderPos_ParentInOrderPos.FirstOrDefault()?.PickingPos_InOrderPos.FirstOrDefault()?.Picking;

            if (picking == null)
                return;

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo();
                info.Entities.Add(new PAOrderInfoEntry(nameof(Picking), picking.PickingID));
                await service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledShowPickingOrder()
        {
            return CurrentDeliveryNote != null;
        }

        #endregion

        #region InOrderPos
        [ACMethodInfo(DeliveryNote.ClassName, "en{'Find open order lines'}de{'Offene Bestellpos. suchen'}", 602, false, Description = "Re-executes the search for open purchase order positions and refreshes the open order lines list.")]
        public void RefreshInOrderPosList()
        {
            if (_ActivateInOpen && AccessInOrderPos != null)
                AccessInOrderPos.NavSearch(DatabaseApp);
            OnPropertyChanged("InOrderPosList");
        }

        [ACMethodInfo("", "en{'Show purchase order'}de{'Bestellung anzeigen'}", 603, false, Description = "Opens the purchase order dialog for the purchase order of the selected delivery note position.")]
        public async Task ShowInOrder()
        {
            InOrder inOrder = SelectedDeliveryNotePos?.InOrderPos?.InOrder;

            if (inOrder != null)
            {
                PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
                if (service != null)
                {
                    PAOrderInfo info = new PAOrderInfo();
                    info.Entities.Add(new PAOrderInfoEntry(nameof(InOrder), inOrder.InOrderID));
                    await service.ShowDialogOrder(this, info);
                }
            }
        }

        public bool IsEnabledShowInOrder()
        {
            return SelectedDeliveryNotePos != null && SelectedDeliveryNotePos.InOrderPos != null;
        }

        #endregion

        #region FacilityPreBooking

        [ACMethodInteraction("FacilityPreBooking", "en{'New Posting'}de{'Neue Buchung'}", (short)MISort.New, true, "SelectedFacilityPreBooking", Global.ACKinds.MSMethodPrePost, Description = "Creates a new pre-booking (not yet posted goods receipt booking) for the current delivery note position.")]
        public void NewFacilityPreBooking()
        {
            if (!IsEnabledNewFacilityPreBooking())
                return;
            if (!PreExecute("NewFacilityPreBooking"))
                return;
            CurrentFacilityPreBooking = InDeliveryNoteManager.NewFacilityPreBooking(ACFacilityManager, DatabaseApp, CurrentDeliveryNotePos);
            OnPropertyChanged("CurrentACMethodBooking");
            OnPropertyChanged("FacilityPreBookingList");
            PostExecute("NewFacilityPreBooking");
        }

        public bool IsEnabledNewFacilityPreBooking()
        {
            if (CurrentDeliveryNotePos == null || CurrentDeliveryNotePos.InOrderPos == null)
                return false;
            return true;
        }

        [ACMethodInteraction("FacilityPreBooking", "en{'Cancel Posting'}de{'Buchung abbrechen'}", (short)MISort.Cancel, true, "SelectedFacilityPreBooking", Global.ACKinds.MSMethodPrePost, Description = "Creates a cancellation pre-booking for the current delivery note position (only if no pre-booking exists yet).")]
        public void CancelFacilityPreBooking()
        {
            if (!IsEnabledCancelFacilityPreBooking())
                return;
            if (!PreExecute("CancelFacilityPreBooking"))
                return;
            var result = InDeliveryNoteManager.CancelFacilityPreBooking(ACFacilityManager, DatabaseApp, CurrentDeliveryNotePos);
            if (result != null && result.Any())
            {
                CurrentFacilityPreBooking = result.FirstOrDefault();
                OnPropertyChanged("CurrentACMethodBooking");
                OnPropertyChanged("FacilityPreBookingList");
            }
            PostExecute("CancelFacilityPreBooking");
        }

        public bool IsEnabledCancelFacilityPreBooking()
        {
            if (CurrentDeliveryNotePos == null
                || CurrentDeliveryNotePos.InOrderPos == null
                || (FacilityPreBookingList != null && FacilityPreBookingList.Any()))
                return false;
            return true;
        }

        [ACMethodInteraction("FacilityPreBooking", "en{'Delete Posting'}de{'Lösche Buchung'}", (short)MISort.Delete, true, "SelectedDeliveryNotePos", Global.ACKinds.MSMethodPrePost, Description = "Deletes the current pre-booking.")]
        public void DeleteFacilityPreBooking()
        {
            if (!IsEnabledDeleteFacilityPreBooking())
                return;
            if (!PreExecute("DeleteFacilityPreBooking"))
                return;
            Msg msg = CurrentFacilityPreBooking.DeleteACObject(DatabaseApp, true);
            if (msg != null)
            {
                Messages.MsgAsync(msg);
                return;
            }
            else
            {
                CurrentFacilityPreBooking = null;
                OnPropertyChanged("FacilityPreBookingList");
            }
            PostExecute("DeleteFacilityPreBooking");
        }

        public bool IsEnabledDeleteFacilityPreBooking()
        {
            return CurrentFacilityPreBooking != null;
        }

        [ACMethodInteraction("FacilityPreBooking", "en{'Post Item'}de{'Buche Position'}", (short)MISort.New, true, "SelectedFacilityPreBooking", Global.ACKinds.MSMethodPrePost, Description = "Posts the current pre-booking of the delivery note position.")]
        public virtual async Task BookDeliveryPos()
        {
            await BookCurrentACMethodBooking();
        }

        public bool IsEnabledBookDeliveryPos()
        {
            return IsEnabledBookCurrentACMethodBooking();
        }

        [ACMethodInteraction("FacilityPreBooking", "en{'Post'}de{'Buchen'}", (short)MISort.New, true, "SelectedFacilityPreBooking", Global.ACKinds.MSMethodPrePost, Description = "Posts the current pre-booking as stock inward movement via the FacilityManager, sets the order position state to Completed (or Cancelled for cancellation bookings) and deletes the pre-booking.")]
        public virtual async Task BookCurrentACMethodBooking()
        {
            if (!IsEnabledBookCurrentACMethodBooking())
                return;
            CurrentACMethodBooking.AutoRefresh = true;
            if (CurrentACMethodBooking.InOrderPos != CurrentDeliveryNotePos.InOrderPos)
                CurrentACMethodBooking.InOrderPos = CurrentDeliveryNotePos.InOrderPos;
            if (CurrentDeliveryNotePos.InOrderPos.InOrder.CPartnerCompany != null && CurrentACMethodBooking.CPartnerCompany != CurrentDeliveryNotePos.InOrderPos.InOrder.CPartnerCompany)
                CurrentACMethodBooking.CPartnerCompany = CurrentDeliveryNotePos.InOrderPos.InOrder.CPartnerCompany;

            bool isCancellation = CurrentACMethodBooking.BookingType == GlobalApp.FacilityBookingType.InOrderPosCancel || CurrentACMethodBooking.BookingType == GlobalApp.FacilityBookingType.OutOrderPosCancel;

            await Save();
            if (DatabaseApp.IsChanged)
                return;
            if (!PreExecute(nameof(BookCurrentACMethodBooking)))
                return;
            ACMethodEventArgs result = ACFacilityManager.BookFacility(CurrentACMethodBooking, this.DatabaseApp) as ACMethodEventArgs;
            if (!CurrentACMethodBooking.ValidMessage.IsSucceded() || CurrentACMethodBooking.ValidMessage.HasWarnings())
                await Messages.MsgAsync(CurrentACMethodBooking.ValidMessage);
            else if (result.ResultState == Global.ACMethodResultState.Failed || result.ResultState == Global.ACMethodResultState.Notpossible)
            {
                if (String.IsNullOrEmpty(result.ValidMessage.Message))
                    result.ValidMessage.Message = result.ResultState.ToString();
                await Messages.MsgAsync(result.ValidMessage);
                OnPropertyChanged(nameof(FacilityBookingList));
            }
            else
            {
                DeleteFacilityPreBooking();
                OnPropertyChanged(nameof(FacilityBookingList));
                CurrentDeliveryNotePos.InOrderPos.TopParentInOrderPos.RecalcActualQuantity();
                if (isCancellation)
                {
                    MDInOrderPosState state = DatabaseApp.MDInOrderPosState.Where(c => c.MDInOrderPosStateIndex == (short)MDInOrderPosState.InOrderPosStates.Cancelled).FirstOrDefault();
                    if (state != null)
                        CurrentDeliveryNotePos.InOrderPos.MDInOrderPosState = state;
                }
                else
                {
                    MDInOrderPosState state = DatabaseApp.MDInOrderPosState.Where(c => c.MDInOrderPosStateIndex == (short)MDInOrderPosState.InOrderPosStates.Completed).FirstOrDefault();
                    if (state != null)
                        CurrentDeliveryNotePos.InOrderPos.MDInOrderPosState = state;
                }
                await Save();
            }
            PostExecute(nameof(BookCurrentACMethodBooking));
        }

        public bool IsEnabledBookCurrentACMethodBooking()
        {
            if (_CurrentACMethodBookingDummy != null)
                return false;
            bool bRetVal = false;
            if (CurrentACMethodBooking != null)
                bRetVal = CurrentACMethodBooking.IsEnabled();
            else
                return false;
            UpdateBSOMsg();
            return bRetVal;
        }

        [ACMethodCommand("DeliveryNotePos", "en{'Post all'}de{'Buche alle'}", (short)MISort.Cancel, Description = "Posts all pre-bookings of the current delivery note position one after the other.")]
        public virtual async Task BookAllACMethodBookings()
        {
            if (!IsEnabledBookAllACMethodBookings())
                return;
            foreach (FacilityPreBooking facilityPreBooking in FacilityPreBookingList.ToList())
            {
                SelectedFacilityPreBooking = facilityPreBooking;
                if (CurrentFacilityPreBooking == facilityPreBooking)
                    await BookCurrentACMethodBooking();
            }
        }

        public bool IsEnabledBookAllACMethodBookings()
        {
            if (CurrentDeliveryNotePos == null || FacilityPreBookingList == null || !FacilityPreBookingList.Any())
                return false;
            return true;
        }

        [ACMethodInfo("Dialog", "en{'New Lot'}de{'Neue Charge'}", (short)MISort.New, Description = "Opens the lot dialog to create a new lot for the material of the current position (lot-managed materials only) and assigns it to the booking parameters.")]
        public async Task NewFacilityLot()
        {
            if (!IsEnabledNewFacilityLot())
                return;
            ACComponent childBSO = ACUrlCommand("?FacilityLotDialog") as ACComponent;
            if (childBSO == null)
                childBSO = StartComponent("FacilityLotDialog", null, new object[] { }) as ACComponent;
            if (childBSO == null)
                return;
            var dlgResultAsync = childBSO.ACUrlCommand("!ShowDialogNewLot", "", CurrentDeliveryNotePos.InOrderPos.Material) as Task<VBDialogResult>;
            VBDialogResult dlgResult = await dlgResultAsync;
            if (dlgResult.SelectedCommand == eMsgButton.OK)
            {
                FacilityLot result = dlgResult.ReturnValue as FacilityLot;
                if (result != null)
                {
                    await Save();
                    CurrentACMethodBooking.InwardFacilityLot = result;
                    OnNewCreatedFacilityLot(result);
                    if (AccessBookingFacilityLot != null)
                        AccessBookingFacilityLot.NavSearch(DatabaseApp);
                    await Save();
                }
            }
            await childBSO.Stop();
        }

        public bool IsEnabledNewFacilityLot()
        {
            return CurrentACMethodBooking != null
                && CurrentDeliveryNotePos != null
                && CurrentDeliveryNotePos.InOrderPos != null
                && CurrentDeliveryNotePos.InOrderPos.Material != null
                && CurrentDeliveryNotePos.InOrderPos.Material.IsLotManaged;
        }

        public virtual void OnNewCreatedFacilityLot(FacilityLot lot)
        {
        }

        [ACMethodInfo("Dialog", "en{'Show Lot'}de{'Los anzeigen'}", (short)MISort.New + 1, Description = "Opens the lot dialog showing the lot currently assigned to the booking parameters.")]
        public async Task ShowFacilityLot()
        {
            if (!IsEnabledShowFacilityLot())
                return;
            ACComponent childBSO = ACUrlCommand("?FacilityLotDialog") as ACComponent;
            if (childBSO == null)
                childBSO = StartComponent("FacilityLotDialog", null, new object[] { }) as ACComponent;
            if (childBSO == null)
                return;
            string lotNo = null;
            if (CurrentACMethodBooking.OutwardFacilityLot != null)
                lotNo = CurrentACMethodBooking.OutwardFacilityLot.LotNo;
            else if (CurrentACMethodBooking.InwardFacilityLot != null)
                lotNo = CurrentACMethodBooking.InwardFacilityLot.LotNo;
            else
                return;

            var dlgResultAsync = childBSO.ACUrlCommand("!ShowDialogLot", lotNo) as Task<VBDialogResult>;
            VBDialogResult dlgResult = await dlgResultAsync;
            await childBSO.Stop();
        }

        public bool IsEnabledShowFacilityLot()
        {
            return CurrentACMethodBooking != null
                    && (CurrentACMethodBooking.InwardFacilityLot != null
                        || CurrentACMethodBooking.OutwardFacilityLot != null);
        }

        #region FacilityPreBooking -> Available quants

        /// <summary>
        /// Source Property: ShowDlgAvailableQuants
        /// </summary>
        [ACMethodInfo("ShowDlgInwardAvailableQuants", "en{'Choose quant'}de{'Quant auswählen'}", 999, Description = "Opens the dialog with the available quants (FacilityCharge) of the position material to choose an existing stock quant for the inward booking.")]
        public async Task ShowDlgInwardAvailableQuants()
        {
            if (!IsEnabledShowDlgInwardAvailableQuants())
                return;
            _QuantDialogMaterial = GetPreBookingInwardMaterial();
            _PreBookingAvailableQuantsList = null;
            await ShowDialogAsync(this, "DlgAvailableQuants");
        }

        public bool IsEnabledShowDlgInwardAvailableQuants()
        {
            return CurrentACMethodBooking != null && GetPreBookingInwardMaterial() != null;
        }

        // DlgAvailableQuantsOk
        /// <summary>
        /// Source Property: DlgAvailableQuantsOk
        /// </summary>
        [ACMethodInfo("DlgAvailableQuantsOk", Const.Ok, 999, Description = "Confirms the quant selection: assigns the selected quant to the booking parameters (InwardFacility/InwardFacilityCharge) and closes the dialog.")]
        public void DlgAvailableQuantsOk()
        {
            if (!IsEnabledDlgAvailableQuantsOk())
                return;
            CurrentACMethodBooking.InwardFacility = SelectedPreBookingAvailableQuants.Facility;
            CurrentACMethodBooking.InwardFacilityCharge = SelectedPreBookingAvailableQuants;
            CurrentACMethodBooking.InwardMaterial = null;
            CurrentACMethodBooking.InwardFacilityLot = null;
            OnPropertyChanged("CurrentACMethodBooking");
            CloseTopDialog();
        }

        public bool IsEnabledDlgAvailableQuantsOk()
        {
            return SelectedPreBookingAvailableQuants != null;
        }

        [ACMethodInfo("DlgAvailableQuantsCancel", "en{'Close'}de{'Schließen'}", 999, Description = "Closes the quant selection dialog without changes.")]
        public void DlgAvailableQuantsCancel()
        {
            CloseTopDialog();
        }


        private Material GetPreBookingInwardMaterial()
        {
            if (CurrentACMethodBooking != null
                && CurrentDeliveryNotePos != null
                && CurrentDeliveryNotePos.Material != null)
                return CurrentDeliveryNotePos.Material;
            return null;
        }

        #endregion


        #endregion

        #region Message
        private void UpdateBSOMsg()
        {
            // TODO: Bei BSOFacilityBookCharge die Methode UpdateBSOMsg implementieren
            if (CurrentACMethodBooking == null)
                return;
            if (!CurrentACMethodBooking.ValidMessage.IsSucceded() || CurrentACMethodBooking.ValidMessage.HasWarnings())
            {
                if (!BSOMsg.IsEqual(CurrentACMethodBooking.ValidMessage))
                {
                    BSOMsg.UpdateFrom(CurrentACMethodBooking.ValidMessage);
                }
            }
            else
            {
                if (BSOMsg.MsgDetailsCount > 0)
                    BSOMsg.ClearMsgDetails();
            }
        }
        #endregion

        #region Report
        //[ACMethodCommand(DeliveryNote.ClassName, "en{'Print'}de{'Drucken'}", (short)MISort.QueryPrint, false, Global.ACKinds.MSMethodPrePost)]
        //public void ReportPrint()
        //{
        //    if (!PreExecute("ReportPrint")) return;
        //    // TODO: Drucken
        //    PostExecute("ReportPrint");
        //}
        #endregion

        #region Dialog New DeliveryNote
        public VBDialogResult DialogResult { get; set; }

        [ACMethodInfo("Dialog", "en{'New Delivery Note'}de{'Neuer Lieferschein'}", (short)MISort.QueryPrintDlg, Description = "Entry point for other modules: creates a new delivery note (optionally with the given number) and opens this BSO as modal dialog 'DeliveryNoteDialog'.")]
        public async Task<VBDialogResult> ShowDialogNewDeliveryNote(string DeliveryNoteNo = "")
        {
            New();
            if (!String.IsNullOrEmpty(DeliveryNoteNo))
                CurrentDeliveryNote.DeliveryNoteNo = DeliveryNoteNo;
            await ShowDialogAsync(this, "DeliveryNoteDialog");
            await this.ParentACComponent.StopComponent(this);
            return DialogResult;
        }

        [ACMethodCommand("Dialog", Const.Ok, (short)MISort.Okay, Description = "Dialog OK: returns the current delivery note as dialog result and closes the dialog.")]
        public void DialogOK()
        {
            DialogResult = new VBDialogResult();
            DialogResult.SelectedCommand = eMsgButton.OK;
            DialogResult.ReturnValue = CurrentDeliveryNote;
            CloseTopDialog();
        }

        [ACMethodCommand("Dialog", Const.Cancel, (short)MISort.Cancel, Description = "Dialog Cancel: deletes the newly created (unsaved) delivery note and closes the dialog.")]
        public void DialogCancel()
        {
            if (CurrentDeliveryNote != null && CurrentDeliveryNote.EntityState == EntityState.Added)
                Delete();
            DialogResult = new VBDialogResult();
            DialogResult.SelectedCommand = eMsgButton.Cancel;
            CloseTopDialog();
        }

        [ACMethodInfo("Dialog", "en{'Dialog Delivery Note'}de{'Dialog Lieferschein'}", (short)MISort.QueryPrintDlg, Description = "Entry point for other modules: searches the delivery note with the given number, selects the given position and opens this BSO as modal dialog 'DisplayNoteDialog'.")]
        public async Task ShowDialogNote(string deliveryNoteNo, Guid dNotePosID)
        {
            //AccessPrimary.NavACQueryDefinition.SearchWord = facilityNo;
            ACFilterItem filterItem = AccessPrimary.NavACQueryDefinition.ACFilterColumns.Where(c => c.PropertyName == "DeliveryNoteNo").FirstOrDefault();
            if (filterItem == null)
            {
                filterItem = new ACFilterItem(Global.FilterTypes.filter, "DeliveryNoteNo", Global.LogicalOperators.contains, Global.Operators.and, deliveryNoteNo, false);
                AccessPrimary.NavACQueryDefinition.ACFilterColumns.Insert(0, filterItem);
            }
            else
                filterItem.SearchWord = deliveryNoteNo;

            this.Search();
            if (CurrentDeliveryNote != null && DeliveryNotePosList != null && dNotePosID != Guid.Empty)
            {
                DeliveryNotePos dnPos = DeliveryNotePosList.Where(c => c.DeliveryNotePosID == dNotePosID).FirstOrDefault();
                CurrentDeliveryNotePos = dnPos;
                SelectedDeliveryNotePos = dnPos;
            }
            await ShowDialogAsync(this, "DisplayNoteDialog");
            await this.ParentACComponent.StopComponent(this);
        }

        #endregion

        #region Activation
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

        protected bool _ActivateInOpen = false;
        [ACMethodInfo("Picking", "en{'Activate'}de{'Aktivieren'}", 608, true, Global.ACKinds.MSMethodPrePost, Description = "Called when a tab page is activated; refreshes the open order lines list the first time the assignment page is opened.")]
        public void OnActivate(string page)
        {
            if (!PreExecute("OnActivate"))
                return;
            switch (page)
            {
                case "*AssignInOrderPos":
                case "AssignInOrderPos":
                    if (!_ActivateInOpen)
                    {
                        _ActivateInOpen = true;
                        RefreshInOrderPosList();
                    }
                    break;
                default:
                    break;
            }
            PostExecute("OnActivate");
        }
        #endregion

        #region Show order dialog

        private bool _IsEnabledACProgram = true;
        public bool IsEnabledACProgram
        {
            get
            {
                return _IsEnabledACProgram;
            }
            set
            {
                _IsEnabledACProgram = value;
            }
        }


        [ACMethodInfo("Dialog", "en{'Dialog delivery note'}de{'Dialog Lieferschein'}", (short)MISort.QueryPrintDlg, Description = "Entry point for other modules: searches the delivery note with the given number, selects the given position and opens this BSO as modal dialog 'DisplayOrderDialog'.")]
        public async Task ShowDialogOrder(string deliveryNoteNo, Guid deliveryNotePosID)
        {
            if (AccessPrimary == null)
                return;
            //AccessPrimary.NavACQueryDefinition.SearchWord = facilityNo;
            ACFilterItem filterItem = AccessPrimary.NavACQueryDefinition.ACFilterColumns.Where(c => c.PropertyName == "DeliveryNoteNo").FirstOrDefault();
            if (filterItem == null)
            {
                filterItem = new ACFilterItem(Global.FilterTypes.filter, "DeliveryNoteNo", Global.LogicalOperators.contains, Global.Operators.and, deliveryNoteNo, false);
                AccessPrimary.NavACQueryDefinition.ACFilterColumns.Insert(0, filterItem);
            }
            else
                filterItem.SearchWord = deliveryNoteNo;

            this.Search();
            if (CurrentDeliveryNote != null && deliveryNotePosID != Guid.Empty)
            {
                if (this.DeliveryNotePosList != null && this.DeliveryNotePosList.Any())
                {
                    var deliveryNotePos = this.DeliveryNotePosList.Where(c => c.DeliveryNotePosID == deliveryNotePosID).FirstOrDefault();
                    if (deliveryNotePos != null)
                        SelectedDeliveryNotePos = deliveryNotePos;
                }
            }
            await ShowDialogAsync(this, "DisplayOrderDialog");
            await this.ParentACComponent.StopComponent(this);
            _IsEnabledACProgram = true;
        }

        [ACMethodInfo("Dialog", "en{'Dialog delivery note'}de{'Dialog Lieferschein'}", (short)MISort.QueryPrintDlg + 1, Description = "Entry point for other modules: resolves the delivery note/position (or order log) from the given PAOrderInfo and opens the order dialog.")]
        public async Task ShowDialogOrderInfo(PAOrderInfo paOrderInfo)
        {
            if (AccessPrimary == null || paOrderInfo == null)
                return;

            // Falls Produktionsauftrag
            DeliveryNotePos dnPos = null;
            DeliveryNote dn = null;
            foreach (var entry in paOrderInfo.Entities)
            {
                if (entry.EntityName == DeliveryNote.ClassName)
                {
                    dn = this.DatabaseApp.DeliveryNote
                        .Where(c => c.DeliveryNoteID == entry.EntityID)
                        .FirstOrDefault();
                }
                else if (entry.EntityName == DeliveryNotePos.ClassName)
                {
                    dnPos = this.DatabaseApp.DeliveryNotePos
                        .Include(c => c.DeliveryNote)
                        .Where(c => c.DeliveryNotePosID == entry.EntityID)
                        .FirstOrDefault();
                    if (dnPos != null)
                        dn = dnPos.DeliveryNote;
                }
                else if (entry.EntityName == OrderLog.ClassName)
                {
                    _IsEnabledACProgram = false;
                    OrderLog currentOrderLog = DatabaseApp.OrderLog.FirstOrDefault(c => c.VBiACProgramLogID == entry.EntityID);
                    if (currentOrderLog == null || currentOrderLog.DeliveryNotePos == null)
                        return;
                    dnPos = currentOrderLog.DeliveryNotePos;
                    dn = dnPos.DeliveryNote;
                }
            }

            if (dn == null)
                return;

            await ShowDialogOrder(dn.DeliveryNoteNo, dnPos != null ? dnPos.DeliveryNotePosID : Guid.Empty);
            paOrderInfo.DialogResult = this.DialogResult;
        }
        #endregion

        #region Tracking

        public override ACMenuItemList GetMenu(string vbContent, string vbControl)
        {
            ACMenuItemList aCMenuItems = base.GetMenu(vbContent, vbControl);
            new BSOInDeliveryNoteTrackingMenuBuilder(this, aCMenuItems, vbContent, vbControl);
            return aCMenuItems;
        }

        [ACMethodInfo("OnTrackingCall", "en{'OnTrackingCall'}de{'OnTrackingCall'}", 609, false, Description = "Tracking callback invoked by the framework for order log tracking of delivery note positions.")]
        public void OnTrackingCall(GlobalApp.TrackingAndTracingSearchModel direction, IACObject itemForTrack, object additionalFilter, TrackingEnginesEnum engine)
        {
            TrackingCommonStart trackingCommonStart = new TrackingCommonStart();
            trackingCommonStart.DoTracking(this, direction, itemForTrack, additionalFilter, engine);
        }


        #endregion

        #endregion

        #region Execute-Helper-Handlers

        protected override bool HandleExecuteACMethod(out object result, AsyncMethodInvocationMode invocationMode, string acMethodName, core.datamodel.ACClassMethod acClassMethod, params object[] acParameter)
        {
            result = null;
            switch (acMethodName)
            {
                case nameof(BookAllACMethodBookings):
                    result = BookAllACMethodBookings();
                    return true;
                case nameof(IsEnabledBookAllACMethodBookings):
                    result = IsEnabledBookAllACMethodBookings();
                    return true;
                case nameof(NewFacilityLot):
                    result = NewFacilityLot();
                    return true;
                case nameof(IsEnabledNewFacilityLot):
                    result = IsEnabledNewFacilityLot();
                    return true;
                case nameof(ShowFacilityLot):
                    result = ShowFacilityLot();
                    return true;
                case nameof(IsEnabledShowFacilityLot):
                    result = IsEnabledShowFacilityLot();
                    return true;
                case nameof(ShowDialogNewDeliveryNote):
                    result = ShowDialogNewDeliveryNote(acParameter.Count() == 1 ? (String)acParameter[0] : "");
                    return true;
                case nameof(DialogOK):
                    DialogOK();
                    return true;
                case nameof(DialogCancel):
                    DialogCancel();
                    return true;
                case nameof(ShowDialogNote):
                    result = ShowDialogNote((String)acParameter[0], (Guid)acParameter[1]);
                    return true;
                case nameof(OnActivate):
                    OnActivate((String)acParameter[0]);
                    return true;
                case nameof(ShowDeliveryCompanyRatingComplaint):
                    ShowDeliveryCompanyRatingComplaint();
                    return true;
                case nameof(ShowShipperCompanyRatingComplaint):
                    ShowShipperCompanyRatingComplaint();
                    return true;
                case nameof(IsEnabledShowDeliveryCompanyRatingComplaint):
                    result = IsEnabledShowDeliveryCompanyRatingComplaint();
                    return true;
                case nameof(IsEnabledShowShipperCompanyRatingComplaint):
                    result = IsEnabledShowShipperCompanyRatingComplaint();
                    return true;
                case nameof(Save):
                    result = Save();
                    return true;
                case nameof(IsEnabledSave):
                    result = IsEnabledSave();
                    return true;
                case nameof(UndoSave):
                    UndoSave();
                    return true;
                case nameof(IsEnabledUndoSave):
                    result = IsEnabledUndoSave();
                    return true;
                case nameof(Load):
                    Load(acParameter.Count() == 1 ? (Boolean)acParameter[0] : false);
                    return true;
                case nameof(IsEnabledLoad):
                    result = IsEnabledLoad();
                    return true;
                case nameof(New):
                    New();
                    return true;
                case nameof(IsEnabledNew):
                    result = IsEnabledNew();
                    return true;
                case nameof(Delete):
                    Delete();
                    return true;
                case nameof(IsEnabledDelete):
                    result = IsEnabledDelete();
                    return true;
                case nameof(Search):
                    Search();
                    return true;
                case nameof(DeliveryNoteReady):
                    DeliveryNoteReady();
                    return true;
                case nameof(IsEnabledDeliveryNoteReady):
                    result = IsEnabledDeliveryNoteReady();
                    return true;
                case nameof(Delivered):
                    Delivered();
                    return true;
                case nameof(IsEnabledDelivered):
                    result = IsEnabledDelivered();
                    return true;
                case nameof(CancelDelivery):
                    result = CancelDelivery();
                    return true;
                case nameof(IsEnabledCancelDelivery):
                    result = IsEnabledCancelDelivery();
                    return true;
                case nameof(AssignInOrderPos):
                    AssignInOrderPos();
                    return true;
                case nameof(IsEnabledAssignInOrderPos):
                    result = IsEnabledAssignInOrderPos();
                    return true;
                case nameof(UnassignInOrderPos):
                    UnassignInOrderPos();
                    return true;
                case nameof(IsEnabledUnassignInOrderPos):
                    result = IsEnabledUnassignInOrderPos();
                    return true;
                case nameof(FilterDialogInOrderPos):
                    result = FilterDialogInOrderPos();
                    return true;
                case nameof(RefreshInOrderPosList):
                    RefreshInOrderPosList();
                    return true;
                case nameof(CreateNewLabOrderFromInOrder):
                    result = CreateNewLabOrderFromInOrder();
                    return true;
                case nameof(IsEnabledCreateNewLabOrderFromInOrder):
                    result = IsEnabledCreateNewLabOrderFromInOrder();
                    return true;
                case nameof(ShowLabOrderFromInOrder):
                    result = ShowLabOrderFromInOrder();
                    return true;
                case nameof(IsEnabledShowLabOrderFromInOrder):
                    result = IsEnabledShowLabOrderFromInOrder();
                    return true;
                case nameof(AssignPicking):
                    AssignPicking();
                    return true;
                case nameof(IsEnabledAssignPicking):
                    result = IsEnabledAssignPicking();
                    return true;
                case nameof(NewFacilityPreBooking):
                    NewFacilityPreBooking();
                    return true;
                case nameof(IsEnabledNewFacilityPreBooking):
                    result = IsEnabledNewFacilityPreBooking();
                    return true;
                case nameof(CancelFacilityPreBooking):
                    CancelFacilityPreBooking();
                    return true;
                case nameof(IsEnabledCancelFacilityPreBooking):
                    result = IsEnabledCancelFacilityPreBooking();
                    return true;
                case nameof(DeleteFacilityPreBooking):
                    DeleteFacilityPreBooking();
                    return true;
                case nameof(IsEnabledDeleteFacilityPreBooking):
                    result = IsEnabledDeleteFacilityPreBooking();
                    return true;
                case nameof(BookDeliveryPos):
                    result = BookDeliveryPos();
                    return true;
                case nameof(IsEnabledBookDeliveryPos):
                    result = IsEnabledBookDeliveryPos();
                    return true;
                case nameof(BookCurrentACMethodBooking):
                    result = BookCurrentACMethodBooking();
                    return true;
                case nameof(IsEnabledBookCurrentACMethodBooking):
                    result = IsEnabledBookCurrentACMethodBooking();
                    return true;
                case nameof(ShowDialogOrder):
                    result = ShowDialogOrder((String)acParameter[0], (Guid)acParameter[1]);
                    return true;
                case nameof(ShowDialogOrderInfo):
                    result = ShowDialogOrderInfo((PAOrderInfo)acParameter[0]);
                    return true;
                case nameof(ShowDlgInwardAvailableQuants):
                    result = ShowDlgInwardAvailableQuants();
                    return true;
                case nameof(IsEnabledShowDlgInwardAvailableQuants):
                    result = IsEnabledShowDlgInwardAvailableQuants();
                    return true;
                case nameof(DlgAvailableQuantsOk):
                    DlgAvailableQuantsOk();
                    return true;
                case nameof(IsEnabledDlgAvailableQuantsOk):
                    result = IsEnabledDlgAvailableQuantsOk();
                    return true;
                case nameof(DlgAvailableQuantsCancel):
                    DlgAvailableQuantsCancel();
                    return true;
                case nameof(CreateOrUpdatePicking):
                    CreateOrUpdatePicking();
                    return true;
                case nameof(IsEnabledCreateOrUpdatePicking):
                    result = IsEnabledCreateOrUpdatePicking();
                    return true;
                case nameof(ShowPickingOrder):
                    result = ShowPickingOrder();
                    return true;
                case nameof(IsEnabledShowPickingOrder):
                    result = IsEnabledShowPickingOrder();
                    return true;
                default:
                    break;
            }
            return base.HandleExecuteACMethod(out result, invocationMode, acMethodName, acClassMethod, acParameter);
        }

        public override IEnumerable<string> GetPropsToObserveForIsEnabled(string acMethodName)
        {
            switch (acMethodName)
            {
                #region Always Enabled
                case nameof(Search):
                    return new string[] { nameof(InitState) };
                case nameof(IsEnabledNew):
                    return new string[] { nameof(InitState) };
                #endregion

                #region Load
                case nameof(Load):
                case nameof(IsEnabledLoad):
                    return new string[] { nameof(ACState), nameof(SelectedDeliveryNote) };
                #endregion

                #region Delete
                case nameof(Delete):
                case nameof(IsEnabledDelete):
                    return new string[] { nameof(CurrentDeliveryNote) };
                #endregion

                #region DeliveryNote State Transitions
                case nameof(DeliveryNoteReady):
                case nameof(IsEnabledDeliveryNoteReady):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(InitState) };
                case nameof(Delivered):
                case nameof(IsEnabledDelivered):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(InitState) };
                case nameof(CancelDelivery):
                case nameof(IsEnabledCancelDelivery):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(InitState) };
                #endregion

                #region InOrderPos Assignment
                case nameof(AssignInOrderPos):
                case nameof(IsEnabledAssignInOrderPos):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(CurrentDeliveryNotePos), nameof(InitState) };
                case nameof(UnassignInOrderPos):
                case nameof(IsEnabledUnassignInOrderPos):
                    return new string[] { nameof(CurrentDeliveryNotePos), nameof(InitState) };
                case nameof(FilterDialogInOrderPos):
                    return new string[] { nameof(InitState) };
                case nameof(RefreshInOrderPosList):
                    return new string[] { nameof(InitState) };
                #endregion

                #region Lab Order
                case nameof(CreateNewLabOrderFromInOrder):
                case nameof(IsEnabledCreateNewLabOrderFromInOrder):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(InitState) };
                case nameof(ShowLabOrderFromInOrder):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(InitState) };
                #endregion

                #region Picking
                case nameof(AssignPicking):
                case nameof(IsEnabledAssignPicking):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(InitState) };
                case nameof(CreateOrUpdatePicking):
                case nameof(IsEnabledCreateOrUpdatePicking):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(InitState) };
                case nameof(ShowPickingOrder):
                case nameof(IsEnabledShowPickingOrder):
                    return new string[] { nameof(InitState) };
                #endregion

                #region Facility Pre Booking
                case nameof(NewFacilityPreBooking):
                case nameof(IsEnabledNewFacilityPreBooking):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(InitState) };
                case nameof(CancelFacilityPreBooking):
                case nameof(IsEnabledCancelFacilityPreBooking):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(InitState) };
                case nameof(DeleteFacilityPreBooking):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(InitState) };
                #endregion

                #region Dialog
                case nameof(DialogOK):
                    return new string[] { nameof(InitState) };
                case nameof(DialogCancel):
                    return new string[] { nameof(ACState), nameof(InitState) };
                case nameof(ShowDialogNote):
                    return new string[] { nameof(InitState) };
                case nameof(ShowDialogNewDeliveryNote):
                    return new string[] { nameof(InitState) };
                #endregion

                #region Rating
                case nameof(IsEnabledDeliveryCompanyRating):
                    return new string[] { nameof(CurrentDeliveryNote) };
                case nameof(IsEnabledShipperCompanyRating):
                    return new string[] { nameof(CurrentDeliveryNote) };
                case nameof(IsEnabledFinisherCompanyRating):
                    return new string[] { nameof(CurrentDeliveryNote) };
                case nameof(ShowDeliveryCompanyRatingComplaint):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(InitState) };
                case nameof(ShowShipperCompanyRatingComplaint):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(InitState) };
                case nameof(ShowFinisherCompanyRatingComplaint):
                    return new string[] { nameof(CurrentDeliveryNote), nameof(InitState) };
                #endregion

                #region Booking
                case nameof(BookDeliveryPos):
                    return new string[] { nameof(CurrentDeliveryNotePos), nameof(InitState) };
                case nameof(BookCurrentACMethodBooking):
                    return new string[] { nameof(CurrentDeliveryNotePos), nameof(InitState) };
                #endregion

                #region Available Quantities Dialog
                case nameof(ShowDlgInwardAvailableQuants):
                case nameof(IsEnabledShowDlgInwardAvailableQuants):
                    return new string[] { nameof(InitState) };
                case nameof(DlgAvailableQuantsOk):
                    return new string[] { nameof(InitState) };
                case nameof(DlgAvailableQuantsCancel):
                    return new string[] { nameof(ACState), nameof(InitState) };
                #endregion

                #region Order Dialog
                case nameof(ShowDialogOrder):
                    return new string[] { nameof(InitState) };
                case nameof(ShowDialogOrderInfo):
                    return new string[] { nameof(InitState) };
                #endregion
            }
            return base.GetPropsToObserveForIsEnabled(acMethodName);
        }

        #endregion
    }
}
