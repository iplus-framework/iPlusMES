// Copyright (c) 2024, gipSoft d.o.o.
// Licensed under the GNU GPLv3 License. See LICENSE file in the project root for full license information.
// ***********************************************************************
// Assembly         : gip.bso.facility
// Author           : DLisak
// Created          : 10-16-2012
//
// Last Modified By : DLisak
// Last Modified On : 11-08-2012
// ***********************************************************************
// <copyright file="BSOFacilityBookCell.cs" company="gip mbh, Oftersheim, Germany">
//     Copyright (c) gip mbh, Oftersheim, Germany. All rights reserved.
// </copyright>
// <summary></summary>
// ***********************************************************************
using gip.core.autocomponent;
using gip.core.datamodel;
using gip.mes.datamodel;
using gip.mes.facility;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using static gip.mes.datamodel.MDFacilityManagementType;

namespace gip.bso.facility
{
    /// <summary>
    /// Business object (App) "Bin Management" for booking stock movements on a single storage bin (facility):
    /// inward postings (goods receipt), outward postings (goods issue), stock transfers (relocations),
    /// locking and releasing of stock, marking a bin as (not) available, stock adjustment (matching)
    /// and reassignment of the material of a bin. It also shows the stock and the quants (facility charges) of the bin.
    /// This class extends the <see cref="BSOFacilityBase"/>.
    /// To search bins enter the search string in the SearchWord property.
    /// The database result is copied to the FacilityList property.
    /// Then call NavigateFirst() method to set CurrentFacility with the first record in the list.
    /// CurrentFacility is used to display and edit the currently selected bin (material, partslist, tolerance, inward/outward enabled, comment).
    /// Property changes should always be made to CurrentFacility and when all field values have been changed, the Save() method should be called to save the changes in the database before navigating to the next record. UndoSave() discards the changes. Load() re-reads the current bin if another user changed it in the background.
    /// The quants (FacilityCharge) of the current bin are provided in the FacilityChargeList property; the selected quant is in SelectedFacilityCharge and CurrentFacilityCharge.
    /// The booking parameters for each booking type are provided as ACMethodBooking objects: CurrentBookParamInwardMovement, CurrentBookParamOutwardMovement, CurrentBookParamRelocation, CurrentBookParamReleaseAndLock, CurrentBookParamNotAvailable, CurrentBookParamMatching and CurrentBookParamReassignMat. The booking parameters of the active posting tab are also reachable via CurrentBookParam. ClearBookingData() resets all booking parameters (button "New Bookingrecord").
    /// To post an inward movement set the quantity on CurrentBookParamInwardMovement.InwardQuantity (and optionally lot, balancing mode, movement reason, contractual partner, comment) and call InwardFacilityMovement(). If the bin is connected to a plant component (physical transport) the user is asked whether the movement should run in automatic mode; in that case a picking order may be created and a workflow started instead of a direct booking.
    /// To create a new lot for the inward booking call InwardFacilityLotGenerateDlg() (button "New Lot"), which opens the lot dialog and assigns the new lot to CurrentBookParamInwardMovement.InwardFacilityLot.
    /// To post an outward movement set CurrentBookParamOutwardMovement.OutwardQuantity and call OutwardFacilityMovement().
    /// To relocate stock set CurrentBookParamRelocation.OutwardQuantity and the target bin CurrentBookParamRelocation.InwardFacility and call FacilityRelocation(). CompleteFacilityRelocation() relocates all quants of the source bin after a confirmation question. If the material requires charge reservation, a dialog for selecting the quants (SelectChargeForRelocationDlg) is shown; the selected quants and their RelocationQuantity are booked via FacilityPreBookings. The helper methods DistributeRelocationQuantityToAvailableQuants(), DistributeRelocationQuantOnSelection() and CompleteChargeSelection() distribute the relocation quantity to the quants; the SelectAllFacilityCharges property selects/deselects all quants.
    /// To lock or release the stock call LockFacility(), LockFacilityAbsolute(), ReleaseFacility() or ReleaseFacilityAbsolute(); these book a release state on the current bin.
    /// NotAvailableFacility() marks the bin as "not available" (e.g. silo empty); AvailableFacility() resets this state (optionally restoring the last stock after a confirmation question).
    /// StartFacilityAdjust() starts a stock adjustment (matching) of the bin against the booked stock.
    /// FacilityReassign() reassigns the material/partslist of the bin (CurrentBookParamReassignMat.InwardMaterial / InwardPartslist).
    /// NavigateToFacilityCharge(), NavigateToFacilityLot(), NavigateToOrder(), NavigateToFacilityOverview(), NavigateToFacilityLotOverview() and NavigateToMaterialOverview() open the corresponding dialogs/overviews for the selected quant or bin.
    /// ShowDialogFacility(facilityNo) opens this BSO as a dialog for a given bin number (used by other modules); DialogOK()/DialogCancel() close it.
    /// Visit https://github.com/search?q=org%3Aiplus-framework%20BSOFacilityBookCell&type=code
    /// </summary>
    [ACClassInfo(Const.PackName_VarioFacility, "en{'Bin Management'}de{'Behälterverwaltung'}", Global.ACKinds.TACBSO, Global.ACStorableTypes.NotStorable, true, true, Const.QueryPrefix + Facility.ClassName,
                 Description = @"Business object (App) ""Bin Management"" for booking stock movements on a single storage bin (facility): inward postings (goods receipt), outward postings (goods issue), stock transfers (relocations), locking and releasing of stock, marking a bin as (not) available, stock adjustment (matching) and reassignment of the material of a bin. It also shows the stock and the quants (facility charges) of the bin.
                                This class extends the <see cref=""BSOFacilityBase""/>.
                                To search bins enter the search string in the SearchWord property.
                                The database result is copied to the FacilityList property.
                                Then call NavigateFirst() method to set CurrentFacility with the first record in the list.
                                CurrentFacility is used to display and edit the currently selected bin (material, partslist, tolerance, inward/outward enabled, comment).
                                Property changes should always be made to CurrentFacility and when all field values have been changed, the Save() method should be called to save the changes in the database before navigating to the next record. UndoSave() discards the changes. Load() re-reads the current bin if another user changed it in the background.
                                The quants (FacilityCharge) of the current bin are provided in the FacilityChargeList property; the selected quant is in SelectedFacilityCharge and CurrentFacilityCharge.
                                The booking parameters for each booking type are provided as ACMethodBooking objects: CurrentBookParamInwardMovement, CurrentBookParamOutwardMovement, CurrentBookParamRelocation, CurrentBookParamReleaseAndLock, CurrentBookParamNotAvailable, CurrentBookParamMatching and CurrentBookParamReassignMat. The booking parameters of the active posting tab are also reachable via CurrentBookParam. ClearBookingData() resets all booking parameters (button ""New Bookingrecord"").
                                To post an inward movement set the quantity on CurrentBookParamInwardMovement.InwardQuantity (and optionally lot, balancing mode, movement reason, contractual partner, comment) and call InwardFacilityMovement(). If the bin is connected to a plant component (physical transport) the user is asked whether the movement should run in automatic mode; in that case a picking order may be created and a workflow started instead of a direct booking.
                                To create a new lot for the inward booking call InwardFacilityLotGenerateDlg() (button ""New Lot""), which opens the lot dialog and assigns the new lot to CurrentBookParamInwardMovement.InwardFacilityLot.
                                To post an outward movement set CurrentBookParamOutwardMovement.OutwardQuantity and call OutwardFacilityMovement().
                                To relocate stock set CurrentBookParamRelocation.OutwardQuantity and the target bin CurrentBookParamRelocation.InwardFacility and call FacilityRelocation(). CompleteFacilityRelocation() relocates all quants of the source bin after a confirmation question. If the material requires charge reservation, a dialog for selecting the quants (SelectChargeForRelocationDlg) is shown; the selected quants and their RelocationQuantity are booked via FacilityPreBookings. The helper methods DistributeRelocationQuantityToAvailableQuants(), DistributeRelocationQuantOnSelection() and CompleteChargeSelection() distribute the relocation quantity to the quants; the SelectAllFacilityCharges property selects/deselects all quants.
                                To lock or release the stock call LockFacility(), LockFacilityAbsolute(), ReleaseFacility() or ReleaseFacilityAbsolute(); these book a release state on the current bin.
                                NotAvailableFacility() marks the bin as ""not available"" (e.g. silo empty); AvailableFacility() resets this state (optionally restoring the last stock after a confirmation question).
                                StartFacilityAdjust() starts a stock adjustment (matching) of the bin against the booked stock.
                                FacilityReassign() reassigns the material/partslist of the bin (CurrentBookParamReassignMat.InwardMaterial / InwardPartslist).
                                NavigateToFacilityCharge(), NavigateToFacilityLot(), NavigateToOrder(), NavigateToFacilityOverview(), NavigateToFacilityLotOverview() and NavigateToMaterialOverview() open the corresponding dialogs/overviews for the selected quant or bin.
                                ShowDialogFacility(facilityNo) opens this BSO as a dialog for a given bin number (used by other modules); DialogOK()/DialogCancel() close it.
                                Visit https://github.com/search?q=org%3Aiplus-framework%20BSOFacilityBookCell&type=code")]
    [ACQueryInfo(Const.PackName_VarioFacility, Const.QueryPrefix + "BookingFacility", "en{'Storage Bin'}de{'Lagerplatz'}", typeof(Facility), Facility.ClassName, MDFacilityType.ClassName + "\\MDFacilityTypeIndex", "FacilityNo")]
    public class BSOFacilityBookCell : BSOFacilityBase
    {


        /// <summary>
        /// The _ book param inward movement
        /// </summary>
        ACMethodBooking _BookParamInwardMovement;
        ACMethodBooking _BookParamInwardMovementClone;

        /// <summary>
        /// The _ book param outward movement
        /// </summary>
        ACMethodBooking _BookParamOutwardMovement;
        ACMethodBooking _BookParamOutwardMovementClone;

        /// <summary>
        /// The _ book param relocation
        /// </summary>
        ACMethodBooking _BookParamRelocation;
        ACMethodBooking _BookParamRelocationClone;

        /// <summary>
        /// The _ book param release and lock
        /// </summary>
        ACMethodBooking _BookParamReleaseAndLock;
        ACMethodBooking _BookParamReleaseAndLockClone;

        /// <summary>
        /// The _ book param not available
        /// </summary>
        ACMethodBooking _BookParamNotAvailable;
        ACMethodBooking _BookParamNotAvailableClone;

        /// <summary>
        /// The _ act booking param
        /// </summary>
        ACMethodBooking _ActBookingParam;

        /// <summary>
        /// The _ booking parameter matching
        /// </summary>
        ACMethodBooking _BookParamMatching;
        ACMethodBooking _BookParamMatchingClone;

        ACMethodBooking _BookParamReassignMat;
        ACMethodBooking _BookParamReassignMatClone;

        #region c´tors

        /// <summary>
        /// Initializes a new instance of the <see cref="BSOFacilityBookCell"/> class.
        /// </summary>
        /// <param name="typeACClass">The type AC class.</param>
        /// <param name="content">The content.</param>
        /// <param name="parentACObject">The parent AC object.</param>
        /// <param name="parameter">The parameter.</param>
        /// <param name="acIdentifier">The ac identifier.</param>
        public BSOFacilityBookCell(gip.core.datamodel.ACClass typeACClass, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
            : base(typeACClass, content, parentACObject, parameter)
        {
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
            Search();
            return true;
        }

        public override async Task<bool> ACDeInit(bool deleteACClassTask = false)
        {
            this._SelectedFacilityCharge = null;
            this._CurrentFacilityCharge = null;
            this._BookParamInwardMovement = null;
            this._BookParamInwardMovementClone = null;
            this._BookParamMatching = null;
            this._BookParamMatchingClone = null;
            this._BookParamNotAvailable = null;
            this._BookParamNotAvailableClone = null;
            this._BookParamOutwardMovement = null;
            this._BookParamOutwardMovementClone = null;
            this._BookParamReassignMat = null;
            this._BookParamReassignMatClone = null;
            this._BookParamReleaseAndLock = null;
            this._BookParamReleaseAndLockClone = null;
            this._BookParamRelocation = null;
            this._BookParamRelocationClone = null;
            this._AccessBookingFacility = null;

            if (_AccessPrimary != null)
                _AccessPrimary.NavSearchExecuting -= _AccessPrimary_NavSearchExecuting;

            var b = await base.ACDeInit(deleteACClassTask);
            if (_AccessBookingFacility != null)
            {
                await _AccessPrimary.ACDeInit(false);
                _AccessPrimary = null;
            }
            if (_AccessPrimary != null)
            {
                await _AccessPrimary.ACDeInit(false);
                _AccessPrimary = null;
            }
            return b;
        }
        #endregion

        #region BSO->ACProperty

        public VBDialogResult Dialog_Result;

        #region BSO->ACProperty->BookingParam
        /// <summary>
        /// Gets the current book param.
        /// </summary>
        /// <value>The current book param.</value>
        [ACPropertyCurrent(701, "BookParam", Description =
            "Gets the booking parameters of the currently active posting tab (inward, outward, relocation, release/lock, availability or reassignment). Set by OnActivate() when the user switches a posting tab.")]
        public ACMethodBooking CurrentBookParam
        {
            get
            {
                return _ActBookingParam;
            }
            protected set
            {
                _ActBookingParam = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Gets the current book param inward movement.
        /// </summary>
        /// <value>The current book param inward movement.</value>
        [ACPropertyCurrent(702, "BookParamInwardMovement", Description =
            "Gets the booking parameters for the inward posting (goods receipt) on the current bin. Set InwardQuantity and optional values here, then call InwardFacilityMovement().")]
        public ACMethodBooking CurrentBookParamInwardMovement
        {
            get
            {
                return _BookParamInwardMovement;
            }
            protected set
            {
                _BookParamInwardMovement = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Gets the current book param outward movement.
        /// </summary>
        /// <value>The current book param outward movement.</value>
        [ACPropertyCurrent(703, "BookParamOutwardMovement", Description =
            "Gets the booking parameters for the outward posting (goods issue) from the current bin. Set OutwardQuantity and optional values here, then call OutwardFacilityMovement().")]
        public ACMethodBooking CurrentBookParamOutwardMovement
        {
            get
            {
                return _BookParamOutwardMovement;
            }
            protected set
            {
                _BookParamOutwardMovement = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Gets the current book param relocation.
        /// </summary>
        /// <value>The current book param relocation.</value>
        [ACPropertyCurrent(704, "BookParamRelocation", Description =
            "Gets the booking parameters for the stock transfer (relocation). OutwardFacility is the source bin (current bin), set InwardFacility to the target bin and OutwardQuantity, then call FacilityRelocation() or CompleteFacilityRelocation().")]
        public ACMethodBooking CurrentBookParamRelocation
        {
            get
            {
                return _BookParamRelocation;
            }
            protected set
            {
                _BookParamRelocation = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Gets the current book param release and lock.
        /// </summary>
        /// <value>The current book param release and lock.</value>
        [ACPropertyCurrent(705, "BookParamReleaseAndLock", Description =
            "Gets the booking parameters for locking/releasing the stock of the current bin. Used by LockFacility(), LockFacilityAbsolute(), ReleaseFacility() and ReleaseFacilityAbsolute().")]
        public ACMethodBooking CurrentBookParamReleaseAndLock
        {
            get
            {
                return _BookParamReleaseAndLock;
            }
            protected set
            {
                _BookParamReleaseAndLock = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Gets the current book param not available.
        /// </summary>
        /// <value>The current book param not available.</value>
        [ACPropertyCurrent(706, "BookParamNotAvailable", Description =
            "Gets the booking parameters for marking the current bin as (not) available (zero stock state). Used by NotAvailableFacility() and AvailableFacility().")]
        public ACMethodBooking CurrentBookParamNotAvailable
        {
            get
            {
                return _BookParamNotAvailable;
            }
            protected set
            {
                _BookParamNotAvailable = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Gets the current book param matching.
        /// </summary>
        /// <value>The current book param matching.</value>
        [ACPropertyCurrent(707, "BookParamMatching", Description =
            "Gets the booking parameters for the stock adjustment (matching) of the current bin. Used by StartFacilityAdjust().")]
        public ACMethodBooking CurrentBookParamMatching
        {
            get
            {
                return _BookParamMatching;
            }
            protected set
            {
                _BookParamMatching = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Gets the current book param matching.
        /// </summary>
        /// <value>The current book param matching.</value>
        [ACPropertyCurrent(708, "CurrentBookParamReassignMat", Description =
            "Gets the booking parameters for reassigning the material of the current bin. Set InwardMaterial/InwardPartslist here, then call FacilityReassign().")]
        public ACMethodBooking CurrentBookParamReassignMat
        {
            get
            {
                return _BookParamReassignMat;
            }
            protected set
            {
                _BookParamReassignMat = value;
                OnPropertyChanged();
            }
        }


        private bool _BookingFilterMaterial = true;
        [ACPropertyInfo(709, "", "en{'Only show bins with material'}de{'Zeige Lagerpätze mit Material'}", Description =
            "When true, the bin list for booking (BookingFacilityList) shows only storage bin containers that have a material assigned (filtered by the material of the current bin); when false, all storage bins are shown. Changing it rebuilds the filter and re-queries the list.")]
        public bool BookingFilterMaterial
        {
            get
            {
                return _BookingFilterMaterial;
            }
            set
            {
                _BookingFilterMaterial = value;
                OnPropertyChanged();
                RefreshFilterFacilityAccess();
                OnPropertyChanged(nameof(BookingFacilityList));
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
        [ACPropertyAccess(710, "BookingFacility", Description =
            "Gets the navigation access for the bin list used for booking. The query is filtered by facility type (storage bin container or storage bin) and, depending on BookingFilterMaterial, by the material of the current bin.")]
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

        /// <summary>
        /// Its invoked from a WPF-Itemscontrol that wants to refresh its CollectionView because the user has changed the LINQ-Expressiontree in the ACQueryDefinition-Property of IAccess. 
        /// The BSO should execute the query on the database first, to get the new results for refreshing the CollectionView of the control.
        /// If the bso don't want to handle this request or manipulate the ACQueryDefinition it returns false. The WPF-control invokes then the IAccess.NavSearch()-Method itself.  
        /// </summary>
        /// <param name="acAccess">Reference to IAccess that contains the changed query (Property NavACQueryDefinition)</param>
        /// <returns>True if the bso has handled this request and queried the database context. Otherwise it returns false.</returns>
        public override bool ExecuteNavSearch(IAccess acAccess)
        {
            if (acAccess == _AccessBookingFacility)
            {
                _AccessBookingFacility.NavSearch(this.DatabaseApp);
                OnPropertyChanged(nameof(BookingFacilityList));
                return true;
            }
            return base.ExecuteNavSearch(acAccess);
        }

        IQueryable<Facility> _AccessPrimary_NavSearchExecuting(IQueryable<Facility> result)
        {
            IQueryable<Facility> query = result as IQueryable<Facility>;
            if (query != null)
            {
                query.Include(c => c.FacilityStock_Facility)
                        .Include(c => c.Material)
                        .Include(c => c.Partslist)
                        .Include(c => c.MDFacilityType);
            }
            return result;
        }


        [ACPropertyList(711, "BookingFacility", Description =
            "Gets the list of bins (facilities) offered for booking, e.g. as target bins for a relocation. Filtered according to BookingFilterMaterial.")]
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
            if (AccessBookingFacility == null || CurrentFacility == null)
                return;
            bool rebuildACQueryDef = false;
            short fcTypeContainer = (short)FacilityTypesEnum.StorageBinContainer;
            short fcTypeBin = (short)FacilityTypesEnum.StorageBin;
            if (AccessBookingFacility.NavACQueryDefinition.ACFilterColumns.Count <= 0)
            {
                rebuildACQueryDef = true;
            }
            else
            {
                int countFoundCorrect = 0;
                foreach (ACFilterItem filterItem in AccessBookingFacility.NavACQueryDefinition.ACFilterColumns)
                {
                    if (filterItem.FilterType != Global.FilterTypes.filter)
                        continue;
                    if (filterItem.PropertyName == nameof(MDFacilityType) + "\\" + nameof(MDFacilityType.MDFacilityTypeIndex))
                    {
                        if ((BookingFilterMaterial && filterItem.SearchWord == fcTypeContainer.ToString() && filterItem.LogicalOperator == Global.LogicalOperators.equal)
                            || (!BookingFilterMaterial && filterItem.SearchWord == fcTypeBin.ToString() && filterItem.LogicalOperator == Global.LogicalOperators.equal))
                            countFoundCorrect++;
                    }
                    else if (BookingFilterMaterial && filterItem.PropertyName == nameof(Material) + "\\" + nameof(Material.MaterialNo)
                                                   && CurrentFacility != null && CurrentFacility.Material != null)
                    {
                        if (filterItem.SearchWord == CurrentFacility.Material.MaterialNo)
                            countFoundCorrect++;
                    }
                }
                if (BookingFilterMaterial && countFoundCorrect < 2)
                    rebuildACQueryDef = true;
                else if (!BookingFilterMaterial && countFoundCorrect < 1)
                    rebuildACQueryDef = true;
            }
            if (rebuildACQueryDef)
            {
                AccessBookingFacility.NavACQueryDefinition.ClearFilter(true);
                if (BookingFilterMaterial)
                {
                    AccessBookingFacility.NavACQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.filter, nameof(MDFacilityType) + "\\" + nameof(MDFacilityType.MDFacilityTypeIndex), Global.LogicalOperators.equal, Global.Operators.and, fcTypeContainer.ToString(), true));
                    if (CurrentFacility != null && CurrentFacility.Material != null)
                    {
                        AccessBookingFacility.NavACQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.parenthesisOpen, null, Global.LogicalOperators.none, Global.Operators.and, null, false));
                        AccessBookingFacility.NavACQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.filter, nameof(Material) + "\\" + nameof(Material.MaterialNo), Global.LogicalOperators.equal, Global.Operators.or, CurrentFacility.Material.MaterialNo, false));
                        if (CurrentFacility.Material.Material1_ProductionMaterial != null)
                            AccessBookingFacility.NavACQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.filter, nameof(Material) + "\\" + nameof(Material.MaterialNo), Global.LogicalOperators.equal, Global.Operators.or, CurrentFacility.Material.Material1_ProductionMaterial.MaterialNo, false));
                        AccessBookingFacility.NavACQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.parenthesisClose, null, Global.LogicalOperators.none, Global.Operators.and, null, false));
                    }
                }
                else
                {
                    AccessBookingFacility.NavACQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.filter, nameof(MDFacilityType) + "\\" + nameof(MDFacilityType.MDFacilityTypeIndex), Global.LogicalOperators.equal, Global.Operators.and, fcTypeBin.ToString(), true));
                }
                AccessBookingFacility.NavACQueryDefinition.SaveConfig(false);
            }
            AccessBookingFacility.NavSearch(this.DatabaseApp);
        }

        private bool _SelectAllFacilityCharges;
        [ACPropertyInfo(710, "", ConstApp.SelectAll, Description =
            "Selects or deselects all quants (facility charges) in the FacilityChargeList. When selecting, the relocation quantity is distributed to the available quants; when deselecting, the relocation quantities are reset.")]
        public bool SelectAllFacilityCharges
        {
            get
            {
                return _SelectAllFacilityCharges;
            }
            set
            {
                _SelectAllFacilityCharges = value;
                if (FacilityChargeList != null)
                {
                    foreach (FacilityCharge fc in FacilityChargeList)
                    {
                        fc.InIsSelectedProcess = true;
                    }
                    foreach (FacilityCharge fc in FacilityChargeList)
                    {
                        fc.IsSelected = value;
                        if (value)
                        {
                            fc.ReservationState = GlobalApp.ReservationState.New;
                        }
                        else
                        {
                            fc.RelocationQuantity = 0;
                            fc.ReservationState = GlobalApp.ReservationState.ObserveQuantity;
                        }
                    }
                    foreach (FacilityCharge fc in FacilityChargeList)
                    {
                        fc.InIsSelectedProcess = false;
                    }

                    if(value && FacilityChargeList != null && FacilityChargeList.Any())
                    {
                        DistributeRelocationQuantityToAvailableQuants(FacilityChargeList, CurrentBookParamRelocation.InwardQuantity ?? 0);
                    }
                }
            }
        }

        #endregion

        #region BSO->ACProperty->Facility
        public override IAccessNav AccessNav { get { return AccessPrimary; } }
        /// <summary>
        /// The _ access primary
        /// </summary>
        ACAccessNav<Facility> _AccessPrimary;
        /// <summary>
        /// Gets the access primary.
        /// </summary>
        /// <value>The access primary.</value>
        [ACPropertyAccessPrimary(790, Facility.ClassName, Description =
            "Gets the primary navigation access for the bin (facility) search list. The default filter searches in FacilityNo and FacilityName and restricts the result to storage bin containers.")]
        public ACAccessNav<Facility> AccessPrimary
        {
            get
            {
                if (_AccessPrimary == null && ACType != null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQueryByClass(null, PrimaryNavigationquery(), ACType.ACIdentifier);
                    navACQueryDefinition.CheckAndReplaceFilterColumnsIfDifferent(NavigationqueryDefaultFilter);
                    _AccessPrimary = navACQueryDefinition.NewAccessNav<Facility>(Facility.ClassName, this);
                    _AccessPrimary.NavSearchExecuting += _AccessPrimary_NavSearchExecuting;
                }
                return _AccessPrimary;
            }
        }

        private List<ACFilterItem> NavigationqueryDefaultFilter
        {
            get
            {
                return new List<ACFilterItem>()
                {
                    new ACFilterItem(Global.FilterTypes.parenthesisOpen, null, Global.LogicalOperators.none, Global.Operators.and, null, true),
                    new ACFilterItem(Global.FilterTypes.filter, nameof(Facility.FacilityNo), Global.LogicalOperators.contains, Global.Operators.or, null, true, true),
                    new ACFilterItem(Global.FilterTypes.filter, nameof(Facility.FacilityName), Global.LogicalOperators.contains, Global.Operators.or, null, true, true),
                    new ACFilterItem(Global.FilterTypes.parenthesisClose, null, Global.LogicalOperators.none, Global.Operators.and, null, true),
                    new ACFilterItem(Global.FilterTypes.filter, nameof(MDFacilityType) + "\\" + nameof(MDFacilityType.MDFacilityTypeIndex), Global.LogicalOperators.equal, Global.Operators.and, ((Int16)(int)FacilityTypesEnum.StorageBinContainer).ToString(), true)
                };
            }
        }

        /// <summary>
        /// Gets or sets the selected facility.
        /// </summary>
        /// <value>The selected facility.</value>
        [ACPropertySelected(712, Facility.ClassName, Description =
            "Gets or sets the bin (facility) that is selected in the search list. Used by Load() to load the current bin.")]
        public Facility SelectedFacility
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
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Gets or sets the current facility.
        /// </summary>
        /// <value>The current facility.</value>
        [ACPropertyCurrent(713, Facility.ClassName, Description =
            "Gets or sets the currently loaded bin (facility). Edit its properties (material, partslist, tolerance, inward/outward enabled, comment) and call Save() to persist the changes. Changing it refreshes the quant list and resets all booking parameters.")]
        public Facility CurrentFacility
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
                if (CurrentFacility != null)
                    CurrentFacility.PropertyChanged -= CurrentFacility_PropertyChanged;
                AccessPrimary.CurrentNavObject = value;

                if (value != null)
                    value.PropertyChanged += CurrentFacility_PropertyChanged;

                RefreshFacilityChargeList();

                if (FacilityChargeList != null)
                {
                    foreach (FacilityCharge facilityCharge in FacilityChargeList)
                    {
                        facilityCharge.PropertyChanged -= FacilityCharge_PropertyChanged;
                        facilityCharge.PropertyChanged += FacilityCharge_PropertyChanged;
                    }
                }

                OnPropertyChanged(nameof(ContractualPartnerList));
                _FacilityMaterialList = null;
                _MaterialList = null;
                OnPropertyChanged(nameof(FacilityMaterialList));
                OnPropertyChanged(nameof(MaterialList));
                ClearBookingData();
                OnPropertyChanged();
            }
        }

        private void FacilityCharge_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(FacilityCharge.IsSelected))
            {
                    FacilityCharge facilityCharge = sender as FacilityCharge;
                if (!facilityCharge.InIsSelectedProcess)
                {
                    foreach (FacilityCharge fc in FacilityChargeList)
                    {
                        facilityCharge.InIsSelectedProcess = true;
                    }
                    if (!facilityCharge.IsSelected)
                    {
                        facilityCharge.RelocationQuantity = 0;
                    }

                    if (!facilityCharge.IsSelected)
                    {
                        List<FacilityCharge> others = FacilityChargeList.Where(c => c.FacilityChargeID != facilityCharge.FacilityChargeID).ToList();
                        bool anyOtherNotSelected = others.Where(c => !c.IsSelected).Any();
                        if (!anyOtherNotSelected)
                        {
                            // means all other are selected - should ReservationState = ObserveQuantity
                            foreach (FacilityCharge fc in others)
                            {
                                fc.ReservationState = GlobalApp.ReservationState.ObserveQuantity;
                            }
                        }
                    }

                    DistributeRelocationQuantOnSelection(facilityCharge.FacilityChargeID, facilityCharge.IsSelected, CurrentBookParamRelocation.InwardQuantity ?? 0);

                    foreach (FacilityCharge fc in FacilityChargeList)
                    {
                        facilityCharge.InIsSelectedProcess = false;
                    }
                }
            }
        }

        private void CurrentFacility_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Material.MaterialID))
            {
                OnPropertyChanged(nameof(StorageUnitTestList));
                OnPropertyChanged(nameof(ContractualPartnerList));
                _MaterialList = null;
                OnPropertyChanged(nameof(MaterialList));
                if (CurrentFacility != null)
                    CurrentFacility.OnEntityPropertyChanged(nameof(Material));
            }
        }


        /// <summary>
        /// Gets the facility list.
        /// </summary>
        /// <value>The facility list.</value>
        [ACPropertyList(714, Facility.ClassName, Description =
            "Gets the result list of the bin search (SearchWord → Search()). NavigateFirst() sets CurrentFacility to the first record of this list.")]
        public IEnumerable<Facility> FacilityList
        {
            get
            {
                if (AccessPrimary == null)
                    return null;
                return AccessPrimary.NavList;
            }
        }

#if DEBUG
        [ACMethodCommand("", "en{'SerializationTest'}",8000,false, Description = "Debug-only test method that serializes the current bin and the bin list to JSON and writes it to the debug log. Not available in release builds.")]
        public void SerializationTest()
        {
            try
            {
                //var options = gip.core.webservices.MCPToolAppTree.SerializerOptions;

                JsonSerializerOptions options  = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    ReferenceHandler = ReferenceHandler.IgnoreCycles,
                    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                    MaxDepth = 3
                };
                //options.Converters.Add(new gip.core.webservices.ACPropertyJsonConverterFactory(2, null, null));


                string json = JsonSerializer.Serialize(CurrentFacility, options);
                System.Diagnostics.Debug.WriteLine(json);
                Messages.LogDebug(this.GetACUrl(), nameof(SerializationTest), JsonSerializer.Serialize(CurrentFacility, options));
                json = JsonSerializer.Serialize(FacilityList, options);
                System.Diagnostics.Debug.WriteLine(json);
                Messages.LogDebug(this.GetACUrl(), nameof(SerializationTest), JsonSerializer.Serialize(FacilityList, options));
            }
            catch (Exception e)
            {
                Messages.LogException(this.GetACUrl(), nameof(SerializationTest), e);
            }
        }
#endif
        #endregion

        #region BSO->ACProperty->FacilityCharge
        /// <summary>
        /// The _ current facility charge
        /// </summary>
        FacilityCharge _CurrentFacilityCharge;
        /// <summary>
        /// Gets or sets the current facility charge.
        /// </summary>
        /// <value>The current facility charge.</value>
        [ACPropertyCurrent(715, FacilityCharge.ClassName, Description =
            "Gets or sets the current quant (facility charge) of the current bin.")]
        public FacilityCharge CurrentFacilityCharge
        {
            get
            {
                return _CurrentFacilityCharge;
            }
            set
            {
                _CurrentFacilityCharge = value;
                OnPropertyChanged();
            }
        }

        bool _RefreshFCCache = false;
        IEnumerable<FacilityCharge> _FacilityChargeList;
        /// <summary>
        /// Gets the facility charge list.
        /// </summary>
        /// <value>The facility charge list.</value>
        [ACPropertyList(716, FacilityCharge.ClassName, Description =
            "Gets the quants (facility charges) with their stock of the current bin. The IsSelected and RelocationQuantity values of the quants are used by the relocation with charge reservation.")]
        public IEnumerable<FacilityCharge> FacilityChargeList
        {
            get
            {
                if (_FacilityChargeList != null)
                    return _FacilityChargeList;
                if (CurrentFacility == null)
                    return null;
                //CurrentFacility.FacilityCharge_Facility.AutoLoad(this.DatabaseApp);
                //_FacilityChargeList = FacilityManager.s_cQry_FacilityOverviewFacilityCharge(this.DatabaseApp, CurrentFacility.FacilityID, false).AutoMergeOption().ToArray();
                _FacilityChargeList = FacilityManager.s_cQry_FacilityOverviewFacilityCharge(this.DatabaseApp, CurrentFacility.FacilityID, false).ToArray();
                if (_RefreshFCCache && _FacilityChargeList != null && _FacilityChargeList.Any())
                {
                    _RefreshFCCache = false;
                    foreach (var item in _FacilityChargeList)
                    {
                        item.ResetCachedValues();
                    }
                }
                return _FacilityChargeList;
            }
        }


        public virtual void RefreshFacilityChargeList(bool refresh = false)
        {
            OnPropertyChanged(nameof(CurrentFacility));
            if (refresh)
                _RefreshFCCache = true;
            _FacilityChargeList = null;
            OnPropertyChanged(nameof(FacilityChargeList));
            OnPropertyChanged(nameof(IsEnabledPartslist));
        }

        /// <summary>
        /// The _ selected facility charge
        /// </summary>
        FacilityCharge _SelectedFacilityCharge;
        /// <summary>
        /// Gets or sets the selected facility charge.
        /// </summary>
        /// <value>The selected facility charge.</value>
        [ACPropertySelected(717, FacilityCharge.ClassName, Description =
            "Gets or sets the quant (facility charge) that is selected in the quant list. Used by the navigate methods (e.g. NavigateToFacilityCharge(), NavigateToOrder()).")]
        public FacilityCharge SelectedFacilityCharge
        {
            get
            {
                return _SelectedFacilityCharge;
            }
            set
            {
                _SelectedFacilityCharge = value;
                OnPropertyChanged();
            }
        }
        #endregion

        #region BSO->ACProperty->HelperLists
        /// <summary>
        /// Gets the partslist list.
        /// </summary>
        /// <value>The partslist list.</value>
        [ACPropertyList(718, "Partslist", Description =
            "Gets the bills of materials (partslists) of the material of the current bin. Shown in the Reassignment tab to select a new partslist.")]
        public IEnumerable<Partslist> PartslistList
        {
            get
            {
                if (CurrentFacility == null)
                    return null;
                if (CurrentFacility.Material == null)
                    return null;
                return CurrentFacility.Material.Partslist_Material.AsEnumerable();
            }
        }

        /// <summary>
        /// Gets the facility lot list.
        /// </summary>
        /// <value>The facility lot list.</value>
        [ACPropertyList(719, FacilityLot.ClassName, Description =
            "Gets the lots (facility lots) of the material of the current bin. Shown in the lot combo boxes of the posting tabs.")]
        public IEnumerable<FacilityLot> FacilityLotList
        {
            get
            {
                if (CurrentFacility == null)
                    return null;
                if (CurrentFacility.Material == null)
                    return null;
                return CurrentFacility.Material.FacilityLot_Material.AsEnumerable();
            }
        }
        #endregion

        #region BSO->ACProperty->FacilityMaterial
        private FacilityMaterial _SelectedFacilityMaterial;
        /// <summary>
        /// Gets or sets the selected facility material.
        /// </summary>
        /// <value>The selected facility material</value>
        [ACPropertySelected(721, "FacilityMaterial", "en{'Assigned Material'}de{'Zugewiesenes Material'}")]
        public FacilityMaterial SelectedFacilityMaterial
        {
            get
            {
                return _SelectedFacilityMaterial;
            }
            set
            {
                if (_SelectedFacilityMaterial != value)
                {
                    _SelectedFacilityMaterial = value;
                    OnPropertyChanged(nameof(SelectedFacilityMaterial));
                }
            }
        }

        private List<FacilityMaterial> _FacilityMaterialList;
        /// <summary>
        /// Gets the materials assigned to the current facility (FacilityMaterial).
        /// </summary>
        /// <value>The facility material list</value>
        [ACPropertyList(722, "FacilityMaterial")]
        public List<FacilityMaterial> FacilityMaterialList
        {
            get
            {
                if (_FacilityMaterialList == null)
                    _FacilityMaterialList = LoadFacilityMaterialList();
                return _FacilityMaterialList;
            }
            set
            {
                _FacilityMaterialList = value;
                OnPropertyChanged(nameof(FacilityMaterialList));
            }
        }

        private List<FacilityMaterial> LoadFacilityMaterialList()
        {
            if (CurrentFacility == null)
                return new List<FacilityMaterial>();
            return CurrentFacility
                .FacilityMaterial_Facility
                .OrderBy(c => c.Material != null ? c.Material.MaterialNo : "")
                .ToList();
        }

        private Material _SelectedMaterial;
        /// <summary>
        /// Gets or sets the material that shall be assigned to the current facility.
        /// </summary>
        /// <value>The material to assign</value>
        [ACPropertySelected(723, Material.ClassName, "en{'Material to assign'}de{'Zuzuweisendes Material'}")]
        public Material SelectedMaterial
        {
            get
            {
                return _SelectedMaterial;
            }
            set
            {
                if (_SelectedMaterial != value)
                {
                    _SelectedMaterial = value;
                    OnPropertyChanged(nameof(SelectedMaterial));
                }
            }
        }

        private List<Material> _MaterialList;
        /// <summary>
        /// Gets the materials that may be assigned to the current facility.
        /// A material can only be assigned if it has a production material and this
        /// production material is assigned to the current facility (as the facility's
        /// own material or via an existing FacilityMaterial entry).
        /// </summary>
        /// <value>The assignable material list</value>
        [ACPropertyList(724, Material.ClassName)]
        public List<Material> MaterialList
        {
            get
            {
                if (_MaterialList == null)
                    _MaterialList = LoadMaterialList();
                return _MaterialList;
            }
            set
            {
                _MaterialList = value;
                OnPropertyChanged(nameof(MaterialList));
            }
        }

        private List<Material> LoadMaterialList()
        {
            if (CurrentFacility == null)
                return new List<Material>();
            Guid facilityID = CurrentFacility.FacilityID;
            HashSet<Guid> assignedMaterialIDs = new HashSet<Guid>(
                DatabaseApp.FacilityMaterial
                    .Where(c => c.FacilityID == facilityID)
                    .Select(c => c.MaterialID));
            Guid? facilityMaterialID = CurrentFacility.MaterialID;
            return DatabaseApp
                .Material
                .Where(c => c.ProductionMaterialID != null)
                .ToList()
                .Where(c => !assignedMaterialIDs.Contains(c.MaterialID))
                .Where(c => c.ProductionMaterialID.HasValue
                            && (
                                c.ProductionMaterialID.Value == facilityMaterialID
                                || assignedMaterialIDs.Contains(c.ProductionMaterialID.Value)
                            ))
                .OrderBy(c => c.MaterialNo)
                .ToList();
        }

        /// <summary>
        /// Assigns the selected material to the current facility (creates a FacilityMaterial entry).
        /// </summary>
        [ACMethodCommand("", "en{'Assign Material'}de{'Material zuweisen'}", 725)]
        public void AddFacilityMaterial()
        {
            if (!IsEnabledAddFacilityMaterial())
                return;

            FacilityMaterial facilityMaterial = FacilityMaterial.NewACObject(DatabaseApp, null);
            facilityMaterial.Facility = CurrentFacility;
            facilityMaterial.Material = SelectedMaterial;
            CurrentFacility.FacilityMaterial_Facility.Add(facilityMaterial);

            SelectedFacilityMaterial = facilityMaterial;
            RefreshFacilityMaterialLists();
        }

        public bool IsEnabledAddFacilityMaterial()
        {
            if (CurrentFacility == null || SelectedMaterial == null)
                return false;
            return !CurrentFacility.FacilityMaterial_Facility.Any(c => c.MaterialID == SelectedMaterial.MaterialID);
        }

        /// <summary>
        /// Removes the material assignment of the selected FacilityMaterial entry.
        /// </summary>
        [ACMethodCommand("", "en{'Remove Material'}de{'Material entfernen'}", 726)]
        public void DeleteFacilityMaterial()
        {
            if (!IsEnabledDeleteFacilityMaterial())
                return;

            FacilityMaterial facilityMaterial = SelectedFacilityMaterial;
            CurrentFacility.FacilityMaterial_Facility.Remove(facilityMaterial);
            facilityMaterial.DeleteACObject(DatabaseApp, false);
            SelectedFacilityMaterial = null;
            RefreshFacilityMaterialLists();
        }

        public bool IsEnabledDeleteFacilityMaterial()
        {
            return CurrentFacility != null && SelectedFacilityMaterial != null;
        }

        private void RefreshFacilityMaterialLists()
        {
            _MaterialList = null;
            OnPropertyChanged(nameof(MaterialList));
            FacilityMaterialList = LoadFacilityMaterialList();
            OnPropertyChanged(nameof(IsEnabledAddFacilityMaterial));
            OnPropertyChanged(nameof(IsEnabledDeleteFacilityMaterial));
        }
        #endregion

        #region Units
        [ACPropertyList(791, "StorageUnit", Description =
            "Gets the units (MDUnits) of the material of the current bin, offered for the quantity input of the postings.")]
        public IEnumerable<MDUnit> StorageUnitTestList
        {
            get
            {
                if (CurrentFacility == null)
                    return null;
                if (CurrentFacility.Material == null)
                    return null;
                return CurrentFacility.Material.MDUnitList;
            }
        }

        [ACPropertyList(792, "", Description =
            "Gets the contractual partners (companies) of the material of the current bin, offered in the posting dialogs.")]
        public IEnumerable<Company> ContractualPartnerList
        {
            get
            {
                if (CurrentFacility == null)
                    return null;
                if (CurrentFacility.Material == null)
                    return null;
                return CurrentFacility.Material.CompanyMaterial_Material.Where(c => c.Company.IsTenant).Select(c => c.Company);
            }
        }

        #endregion


        #region Message

        private MsgWithDetails _BSOMsg = new MsgWithDetails();
        [ACPropertyInfo(793, "Message", Description =
            "Gets or sets the messages (errors/warnings) of the last booking operation, shown in the Messages panel of the app.")]
        public MsgWithDetails BSOMsg
        {
            get
            {
                return _BSOMsg;
            }
            set
            {
                _BSOMsg = value;
                OnPropertyChanged();
            }
        }

        #endregion
        #endregion

        #region BSO->ACMethod

        #region Allgemein

        /// <summary>
        /// Saves this instance.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Save'}de{'Speichern'}", (short)MISort.Save, false, Global.ACKinds.MSMethodPrePost, Description =
            "Saves the changes of the current bin (CurrentFacility) to the database.")]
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

        /// <summary>
        /// Undoes the save.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Undo'}de{'Nicht speichern'}", (short)MISort.UndoSave, false, Global.ACKinds.MSMethodPrePost, Description =
            "Discards the unsaved changes of the current bin.")]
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

        /// <summary>
        /// Loads this instance.
        /// </summary>
        [ACMethodInteraction(Facility.ClassName, "en{'Load'}de{'Laden'}", (short)MISort.Load, false, "SelectedFacility", Global.ACKinds.MSMethodPrePost, Description =
            "Re-reads the selected bin from the database and makes it the current bin. Use it when another user has changed the bin in the background. Resets the booking parameters afterwards.")]
        public void Load(bool requery = false)
        {
            if (!PreExecute())
                return;
            if (requery || CurrentFacility == null)
                _RefreshFCCache = true;
            LoadEntity<Facility>(requery, () => SelectedFacility, () => CurrentFacility, c => CurrentFacility = c,
                        DatabaseApp.Facility
                                    .Include(c => c.FacilityStock_Facility)
                                    .Include(c => c.Material)
                                    .Include(c => c.MDFacilityType)
                        .Where(c => c.FacilityID == SelectedFacility.FacilityID));
            if (CurrentFacility != null && CurrentFacility.CurrentFacilityStock != null)
                CurrentFacility.CurrentFacilityStock.AutoRefresh(DatabaseApp);
            PostExecute();
            ClearBookingData();
        }

        /// <summary>
        /// Determines whether [is enabled load].
        /// </summary>
        /// <returns><c>true</c> if [is enabled load]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledLoad()
        {
            return SelectedFacility != null;
        }

        /// <summary>
        /// Searches this instance.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Search'}de{'Suchen'}", (short)MISort.Search, Description =
            "Executes the bin search with the current SearchWord and refreshes the FacilityList.")]
        public void Search()
        {
            if (AccessPrimary == null)
                return;
            AccessPrimary.NavSearch(DatabaseApp, MergeOption.OverwriteChanges);
            OnPropertyChanged(nameof(FacilityList));
        }

        /// <summary>
        /// Clears the booking data.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'New Bookingrecord'}de{'Neuer Buchungssatz'}", 701, true, Description =
            "Resets all booking parameters (inward, outward, relocation, release/lock, availability, matching, reassignment) and pre-assigns the current bin and its material's base unit. Called automatically after loading a bin and after each successful booking.")]
        public virtual void ClearBookingData()
        {
            _CheckIsDischargingActiveToFacility = null;
            if (_BookParamInwardMovementClone == null)
                _BookParamInwardMovementClone = ACFacilityManager.ACUrlACTypeSignature("!" + GlobalApp.FBT_InwardMovement_Facility_BulkMaterial, gip.core.datamodel.Database.GlobalDatabase) as ACMethodBooking; // Immer Globalen context um Deadlock zu vermeiden 
            ACMethodBooking clone = _BookParamInwardMovementClone.Clone() as ACMethodBooking;
            if (CurrentFacility != null)
            {
                if (CurrentFacility.Material != null)
                    clone.MDUnit = CurrentFacility.Material.BaseMDUnit;
                clone.InwardFacility = CurrentFacility;
            }
            CurrentBookParamInwardMovement = clone;

            if (_BookParamOutwardMovementClone == null)
                _BookParamOutwardMovementClone = ACFacilityManager.ACUrlACTypeSignature("!" + GlobalApp.FBT_OutwardMovement_Facility_BulkMaterial, gip.core.datamodel.Database.GlobalDatabase) as ACMethodBooking; // Immer Globalen context um Deadlock zu vermeiden 
            clone = _BookParamOutwardMovementClone.Clone() as ACMethodBooking;
            if (CurrentFacility != null)
            {
                if (CurrentFacility.Material != null)
                    clone.MDUnit = CurrentFacility.Material.BaseMDUnit;
                clone.OutwardFacility = CurrentFacility;
            }
            CurrentBookParamOutwardMovement = clone;

            if (_BookParamRelocationClone == null)
                _BookParamRelocationClone = ACFacilityManager.ACUrlACTypeSignature("!" + GlobalApp.FBT_Relocation_Facility_BulkMaterial, gip.core.datamodel.Database.GlobalDatabase) as ACMethodBooking; // Immer Globalen context um Deadlock zu vermeiden 
            clone = _BookParamRelocationClone.Clone() as ACMethodBooking;
            if (CurrentFacility != null)
            {
                if (CurrentFacility.Material != null)
                    clone.MDUnit = CurrentFacility.Material.BaseMDUnit;
                clone.OutwardFacility = CurrentFacility;
            }
            CurrentBookParamRelocation = clone;

            if (_BookParamReleaseAndLockClone == null)
                _BookParamReleaseAndLockClone = ACFacilityManager.ACUrlACTypeSignature("!" + GlobalApp.FBT_ReleaseState_Facility_BulkMaterial, gip.core.datamodel.Database.GlobalDatabase) as ACMethodBooking; // Immer Globalen context um Deadlock zu vermeiden 
            clone = _BookParamReleaseAndLockClone.Clone() as ACMethodBooking;
            if (CurrentFacility != null)
            {
                clone.InwardFacility = CurrentFacility;
            }
            CurrentBookParamReleaseAndLock = clone;

            if (_BookParamNotAvailableClone == null)
                _BookParamNotAvailableClone = ACFacilityManager.ACUrlACTypeSignature("!" + GlobalApp.FBT_ZeroStock_Facility_BulkMaterial, gip.core.datamodel.Database.GlobalDatabase) as ACMethodBooking; // Immer Globalen context um Deadlock zu vermeiden 
            clone = _BookParamNotAvailableClone.Clone() as ACMethodBooking;
            if (CurrentFacility != null)
            {
                clone.InwardFacility = CurrentFacility;
            }
            CurrentBookParamNotAvailable = clone;

            if (_BookParamMatchingClone == null)
                _BookParamMatchingClone = ACFacilityManager.ACUrlACTypeSignature("!" + GlobalApp.FBT_MatchingFacilityStock, gip.core.datamodel.Database.GlobalDatabase) as ACMethodBooking; // Immer Globalen context um Deadlock zu vermeiden 
            clone = _BookParamMatchingClone.Clone() as ACMethodBooking;
            if (CurrentFacility != null)
            {
                clone.InwardFacility = CurrentFacility;
            }
            CurrentBookParamMatching = clone;

            if (_BookParamReassignMatClone == null)
                _BookParamReassignMatClone = ACFacilityManager.ACUrlACTypeSignature("!" + GlobalApp.FBT_Reassign_Facility_BulkMaterial, gip.core.datamodel.Database.GlobalDatabase) as ACMethodBooking; // Immer Globalen context um Deadlock zu vermeiden 
            clone = _BookParamReassignMatClone.Clone() as ACMethodBooking;
            if (CurrentFacility != null)
            {
                clone.OutwardFacility = CurrentFacility;
            }
            CurrentBookParamReassignMat = clone;
        }

        /// <summary>
        /// Determines whether [is enabled clear booking data].
        /// </summary>
        /// <returns><c>true</c> if [is enabled clear booking data]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledClearBookingData()
        {
            return true;
        }

        #endregion

        #region ControlMode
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
                case "CurrentFacility\\Material":
                    return IsEnabledMaterial ? Global.ControlModes.Enabled : Global.ControlModes.Disabled;
                case "CurrentFacility\\Partslist":
                    return IsEnabledPartslist ? Global.ControlModes.Enabled : Global.ControlModes.Disabled;
            }

            if (!String.IsNullOrEmpty(vbControl.VBContent) && vbControl.VBContent.StartsWith("CurrentBookParam"))
            {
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

        #region Buchung Zugang (InwardMovementUnscheduled)
        /// <summary>
        /// Inwards the facility movement.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Post Inward Movement'}de{'Buche Lagerzugang'}", 702, true, Global.ACKinds.MSMethodPrePost, Description =
            "Books the inward movement (goods receipt) on the current bin with the parameters from CurrentBookParamInwardMovement. If the bin is connected to a plant component, the user is asked whether the transport should run in automatic mode; in automatic mode a picking order may be created and the workflow started instead of a direct booking.")]
        public virtual async Task InwardFacilityMovement()
        {
            if (!PreExecute()) return;
            if (CurrentFacility.Partslist != null)
            {
                CurrentBookParamInwardMovement.InwardPartslist = CurrentFacility.Partslist;
                CurrentBookParamInwardMovement.InwardMaterial = CurrentFacility.Material?.Material1_ProductionMaterial != null ? CurrentFacility.Material.Material1_ProductionMaterial : CurrentFacility.Material;
            }

            if (IsPhysicalTransportPossible)
            {
                Global.MsgResult userQuestionAutomatic = Global.MsgResult.No;
                // Question50035: Do you want to run this relocation/transport on the plant in automatic mode?
                userQuestionAutomatic = await Messages.YesNoCancelAsync(this, "Question50035");
                if (userQuestionAutomatic == Global.MsgResult.Yes)
                {
                    gip.core.datamodel.ACClassMethod acClassMethod = null;
                    bool wfRunsBatches = false;

                    WorkflowStartData workflowStartData = await PrepareStartWorkflow(CurrentBookParamInwardMovement);
                    wfRunsBatches = workflowStartData.WfRunsBatches;
                    acClassMethod = workflowStartData.ACClassMethod;

                    if (workflowStartData.Result == false)
                    {
                        ClearBookingData();
                        return;
                    }

                    ACMethodBooking booking = CurrentBookParamInwardMovement;
                    // If Workflow doesn't contain a PWNodeProcessWorkflow => Start relocation directly
                    if (!wfRunsBatches)
                    {
                        if (booking.InwardQuantity.HasValue)
                            booking.InwardQuantity = 0.000001;
                        if (booking.OutwardQuantity.HasValue)
                            booking.OutwardQuantity = 0.000001;
                        BookInwardFacilityMovement();
                        if (booking.FacilityBooking != null)
                        {
                            StartWorkflow(acClassMethod, booking.FacilityBooking);
                        }
                    }
                    // Workflow contains a PWNodeProcessWorkflow => It runs batches => create Picking
                    else
                    {
                        if (ACPickingManager == null)
                        {
                            ClearBookingData();
                            return;
                        }
                        Picking picking = null;
                        MsgWithDetails msgDetails = ACPickingManager.CreateNewPicking(booking, acClassMethod, this.DatabaseApp, this.DatabaseApp.ContextIPlus, true, out picking);
                        if (msgDetails != null && msgDetails.MsgDetailsCount > 0)
                        {
                            await Messages.MsgAsync(msgDetails);
                            ClearBookingData();
                            ACUndoChanges();
                            return;
                        }
                        if (picking == null)
                        {
                            UndoSave();
                            ClearBookingData();
                            return;
                        }
                        await Save();

                        msgDetails = ACPickingManager.ValidateStart(this.DatabaseApp, this.DatabaseApp.ContextIPlus, picking, null, PARole.ValidationBehaviour.Strict, null, true);
                        if (!msgDetails.IsSucceded())
                        {
                            if (String.IsNullOrEmpty(msgDetails.Message))
                            {
                                // Der Auftrag kann nicht gestartet werden weil:
                                msgDetails.Message = Root.Environment.TranslateMessage(this, "Error50643");
                            }
                            await Messages.MsgAsync(msgDetails, Global.MsgResult.OK, eMsgButton.OK);
                            ClearBookingData();
                            return;
                        }
                        else if (msgDetails.HasWarnings())
                        {
                            if (String.IsNullOrEmpty(msgDetails.Message))
                            {
                                //Möchten Sie den Auftrag wirklich starten? Es gibt nämlich folgende Probleme:
                                msgDetails.Message = Root.Environment.TranslateMessage(this, "Question50108");
                            }
                            var userResult = await Messages.MsgAsync(msgDetails, Global.MsgResult.No, eMsgButton.YesNo);
                            if (userResult == Global.MsgResult.No || userResult == Global.MsgResult.Cancel)
                                return;
                        }


                        Global.MsgResult openPicking = Global.MsgResult.No;
                        if (OpenPickingBeforeStart)
                        {
                            // Question50035: Do you want to open the picking order before starting the workflow?
                            openPicking = await Messages.QuestionAsync(this, "Question50106");
                        }

                        bool startWorkflow = true;
                        if (openPicking == Global.MsgResult.Yes)
                        {
                            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
                            if (service != null)
                            {
                                PAOrderInfo info = new PAOrderInfo();
                                info.Entities.Add(
                                new PAOrderInfoEntry()
                                {
                                    EntityID = picking.PickingID,
                                    EntityName = Picking.ClassName
                                });
                                await service.ShowDialogOrder(this, info);
                                if (info.DialogResult != null && info.DialogResult.SelectedCommand == eMsgButton.OK)
                                    startWorkflow = picking.PickingState != PickingStateEnum.WFActive;
                            }
                        }
                        if (startWorkflow)
                        {
                            StartWorkflow(acClassMethod, picking);
                        }
                    }
                }
                else if (userQuestionAutomatic == Global.MsgResult.No)
                    BookInwardFacilityMovement();
            }
            else
                BookInwardFacilityMovement();

            PostExecute();
        }

        protected virtual bool BookInwardFacilityMovement()
        {
            ACMethodEventArgs result = ACFacilityManager.BookFacility(CurrentBookParamInwardMovement, this.DatabaseApp) as ACMethodEventArgs;
            if (!CurrentBookParamInwardMovement.ValidMessage.IsSucceded() || CurrentBookParamInwardMovement.ValidMessage.HasWarnings())
                Messages.MsgAsync(CurrentBookParamInwardMovement.ValidMessage);
            else if (result.ResultState == Global.ACMethodResultState.Failed || result.ResultState == Global.ACMethodResultState.Notpossible)
            {
                if (String.IsNullOrEmpty(result.ValidMessage.Message))
                    result.ValidMessage.Message = result.ResultState.ToString();
                Messages.MsgAsync(result.ValidMessage);
            }
            else
            {
                ClearBookingData();
                RefreshFacilityChargeList();
            }

            return true;
        }


        /// <summary>
        /// Determines whether [is enabled inward facility movement].
        /// </summary>
        /// <returns><c>true</c> if [is enabled inward facility movement]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledInwardFacilityMovement()
        {
            bool bRetVal = CurrentBookParamInwardMovement != null && CurrentBookParamInwardMovement.IsEnabled();
            UpdateBSOMsg();
            return bRetVal;
        }

        [ACMethodCommand(Facility.ClassName, "en{'New Lot'}de{'Neues Los'}", 703, true, Global.ACKinds.MSMethodPrePost, Description =
            "Opens the lot dialog to create a new lot for the material of the current bin and assigns it to the inward booking parameters (InwardFacilityLot). Enabled only when no unsaved changes exist.")]
        public async Task InwardFacilityLotGenerateDlg()
        {
            if (!IsEnabledInwardFacilityLotGenerateDlg()) return;
            ACComponent childBSO = ACUrlCommand("?" + ConstApp.BSOFacilityLot_ChildName) as ACComponent;
            if (childBSO == null)
                childBSO = StartComponent(ConstApp.BSOFacilityLot_ChildName, null, new object[] { }) as ACComponent;
            if (childBSO == null) return;

            var dlgResultAsync = childBSO.ACUrlCommand("!" + ConstApp.BSOFacilityLot_Dialog_ShowDialogNewLot, "", CurrentFacility.Material) as Task<VBDialogResult>;
            VBDialogResult dlgResult = await dlgResultAsync;
            if (dlgResult.SelectedCommand == eMsgButton.OK)
            {
                FacilityLot lot = dlgResult.ReturnValue as FacilityLot;
                CurrentBookParamInwardMovement.InwardFacilityLot = lot;
                OnPropertyChanged(nameof(FacilityLotList));
            }
            if (childBSO != null)
                await childBSO.Stop();
        }

        private bool IsEnabledInwardFacilityLotGenerateDlg()
        {
            return CurrentFacility != null && CurrentFacility.Material != null && !IsEnabledSave();
        }
        #endregion

        #region Buchung Abgang(OutwardMovementUnscheduled)
        /// <summary>
        /// Outwards the facility movement.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Post Outward Movement'}de{'Buche Lagerabgang'}", 704, true, Global.ACKinds.MSMethodPrePost, Description =
            "Books the outward movement (goods issue) from the current bin with the parameters from CurrentBookParamOutwardMovement.")]
        public virtual void OutwardFacilityMovement()
        {
            if (!PreExecute()) return;
            if (CurrentFacility.Partslist != null)
            {
                CurrentBookParamOutwardMovement.OutwardPartslist = CurrentFacility.Partslist;
                CurrentBookParamOutwardMovement.OutwardMaterial = CurrentFacility.Material?.Material1_ProductionMaterial != null ? CurrentFacility.Material.Material1_ProductionMaterial : CurrentFacility.Material;
            }

            ACMethodEventArgs result = ACFacilityManager.BookFacility(CurrentBookParamOutwardMovement, this.DatabaseApp) as ACMethodEventArgs;
            if (!CurrentBookParamOutwardMovement.ValidMessage.IsSucceded() || CurrentBookParamOutwardMovement.ValidMessage.HasWarnings())
                Messages.MsgAsync(CurrentBookParamOutwardMovement.ValidMessage);
            else if (result.ResultState == Global.ACMethodResultState.Failed || result.ResultState == Global.ACMethodResultState.Notpossible)
            {
                if (String.IsNullOrEmpty(result.ValidMessage.Message))
                    result.ValidMessage.Message = result.ResultState.ToString();
                Messages.MsgAsync(result.ValidMessage);
            }
            else
            {
                ClearBookingData();
                RefreshFacilityChargeList();
            }
            PostExecute();
        }
        /// <summary>
        /// Determines whether [is enabled outward facility movement].
        /// </summary>
        /// <returns><c>true</c> if [is enabled outward facility movement]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledOutwardFacilityMovement()
        {
            bool bRetVal = CurrentBookParamOutwardMovement.IsEnabled();
            UpdateBSOMsg();
            return bRetVal;
        }
        #endregion

        #region Umlagerung (Relocation)

        #region Umlagerung (Relocation) -> ACMethods
        /// <summary>
        /// Facilities the relocation.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Post Stock Transfer'}de{'Buche Umlagerung'}", 705, true, Global.ACKinds.MSMethodPrePost, Description =
            "Books the stock transfer (relocation) of the entered quantity from the current bin to the target bin (CurrentBookParamRelocation.InwardFacility). If the material requires charge reservation, a dialog for selecting the quants is shown. With a connected plant component the transport can run in automatic mode (picking order/workflow).")]
        public virtual async Task FacilityRelocation()
        {
            if (!PreExecute()) return;
            if (!IsEnabledFacilityRelocation()) return;
            await DoFacilityRelocation(false);
            PostExecute();
        }

        /// <summary>
        /// Determines whether [is enabled facility relocation].
        /// </summary>
        /// <returns><c>true</c> if [is enabled facility relocation]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledFacilityRelocation()
        {
            CurrentBookParamRelocation.InwardQuantity = CurrentBookParamRelocation.OutwardQuantity;
            bool bRetVal = CurrentBookParamRelocation.IsEnabled();
            UpdateBSOMsg();
            return bRetVal;
        }

        /// <summary>
        /// Facilities the relocation.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Fully relocate source bin'}de{'Quellzelle vollständig umlagern'}", 705, true, Global.ACKinds.MSMethodPrePost, Description =
            "Relocates all quants of the current (source) bin to the target bin after a confirmation question. Same booking logic as FacilityRelocation(), but with the complete stock.")]
        public virtual async Task CompleteFacilityRelocation()
        {
            if (!PreExecute()) return;
            if (!IsEnabledCompleteFacilityRelocation()) return;
            // Question50122
            // BSOFacilityBookCell
            // Do you want relocate all quants from {0} to {1}?
            // Möchten Sie alle Quanten von {0} zum {1} umlagern?
            Global.MsgResult saveQuestion = await Messages.QuestionAsync(this, "Question50122", Global.MsgResult.No, false, CurrentFacility.FacilityNo, CurrentBookParamRelocation.InwardFacility.FacilityNo);
            if (saveQuestion == Global.MsgResult.Yes)
            {
                await DoFacilityRelocation(true);
            }
            PostExecute();
        }

        /// <summary>
        /// Determines whether [is enabled facility relocation].
        /// </summary>
        /// <returns><c>true</c> if [is enabled facility relocation]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledCompleteFacilityRelocation()
        {
            return
                CurrentBookParamRelocation != null
                && CurrentFacility != null
                && CurrentBookParamRelocation.InwardFacility != null
                && CurrentBookParamRelocation.InwardFacility != CurrentFacility
                && FacilityChargeList != null
                && FacilityChargeList.Any();
        }

        /// <summary>
        /// 
        /// </summary>
        [ACMethodInfo(nameof(DlgSelectChargeOk), Const.Ok, 502, Description =
            "Closes the quant selection dialog of the relocation with OK and takes over the summed relocation quantity of the selected quants.")]
        public void DlgSelectChargeOk()
        {
            if (!IsEnabledDlgSelectChargeOk())
                return;
            Dialog_Result.SelectedCommand = eMsgButton.OK;

            CurrentBookParamRelocation.InwardQuantity = GetSelectedFacilityChargeQuantity();

            CloseTopDialog();
        }

        public bool IsEnabledDlgSelectChargeOk()
        {
            return FacilityChargeList != null && FacilityChargeList.Any(c => c.IsSelected);
        }

        /// <summary>
        /// 
        /// </summary>
        [ACMethodInfo(nameof(DlgSelectChargeCancel), Const.Cancel, 500, Description =
            "Closes the quant selection dialog of the relocation with Cancel; no booking is executed.")]
        public void DlgSelectChargeCancel()
        {
            if (!IsEnabledDlgSelectChargeCancel())
                return;
            Dialog_Result.SelectedCommand = eMsgButton.Cancel;
            CloseTopDialog();
        }

        public bool IsEnabledDlgSelectChargeCancel()
        {
            return true;
        }


        #endregion

        #region Umlagerung (Relocation) -> helper methods

        public virtual async Task DoFacilityRelocation(bool completeFacilityRelocation)
        {
            bool nonAutomaticRelocationWithQuantSelection = false;

            if (IsPhysicalTransportPossible)
            {
                Global.MsgResult userQuestionAutomatic = Global.MsgResult.No;
                // Question50035: Do you want to run this relocation/transport on the plant in automatic mode?
                userQuestionAutomatic = await Messages.YesNoCancelAsync(this, "Question50035");
                if (userQuestionAutomatic == Global.MsgResult.Yes)
                {
                    (gip.core.datamodel.ACClassMethod acClMth, bool wfRunBt) = ACFacilityManager.GetFacilityWF(CurrentFacility);
                    gip.core.datamodel.ACClassMethod acClassMethod = null;
                    bool wfRunsBatches = false;
                    if (acClMth != null)
                    {
                        acClassMethod = acClMth;
                        wfRunsBatches = wfRunBt;
                        if (!await SelectAppManager(acClassMethod.ACClass.ACProject))
                        {
                            return;
                        }
                    }
                    else
                    {
                        WorkflowStartData workflowStartData = await PrepareStartWorkflow(CurrentBookParamInwardMovement);
                        wfRunsBatches = workflowStartData.WfRunsBatches;
                        acClassMethod = workflowStartData.ACClassMethod;

                        if (workflowStartData.Result == false)
                        {
                            ClearBookingData();
                            return;
                        }


                        // Question50035
                        // Save selected process workflow ({0}) as default for this facility ({1})?
                        // Ausgewählten Prozess-Workflow ({0}) als Standard für dieser Lagerplatz ({1}) speichern?
                        Global.MsgResult saveQuestion = await Messages.QuestionAsync(this, "Question50110", Global.MsgResult.No, false, acClassMethod.ACCaption, CurrentFacility.FacilityNo);
                        if (saveQuestion == Global.MsgResult.Yes)
                        {

                            CurrentFacility.VBiACClassMethodID = acClassMethod.ACClassMethodID;
                            MsgWithDetails msgWithDetails = DatabaseApp.ACSaveChanges();
                            if (msgWithDetails != null && !msgWithDetails.IsSucceded())
                            {
                                await Messages.MsgAsync(msgWithDetails);
                                Messages.LogMessageMsg(msgWithDetails);
                            }
                        }
                    }

                    ACMethodBooking booking = CurrentBookParamRelocation;
                    // If Workflow doesn't contain a PWNodeProcessWorkflow => Start relocation directly
                    if (!wfRunsBatches)
                    {
                        if (booking.InwardQuantity.HasValue)
                            booking.InwardQuantity = 0.000001;
                        if (booking.OutwardQuantity.HasValue)
                            booking.OutwardQuantity = 0.000001;
                        BookRelocation();
                        if (booking.FacilityBooking != null)
                        {
                            StartWorkflow(acClassMethod, booking.FacilityBooking);
                        }
                    }
                    // Workflow contains a PWNodeProcessWorkflow => It runs batches => create Picking
                    else
                    {
                        if (ACPickingManager == null)
                        {
                            ClearBookingData();
                            return;
                        }
                        Picking picking = null;

                        // Option select charge for Material->IsLotReservationNeeded
                        List<FacilityCharge> lotsForReservation = null;
                        bool needReservations = false;
                        if (
                                booking.OutwardFacility != null
                                && booking.OutwardFacility.Material != null
                                && booking.OutwardFacility.Material.IsLotReservationNeeded
                                && FacilityChargeList != null
                                && FacilityChargeList.Any()
                            )
                        {
                            needReservations = true;
                            Dialog_Result = new VBDialogResult();
                            ResetFacilityChargeSelection();
                            if (completeFacilityRelocation)
                            {
                                CompleteChargeSelection();
                                lotsForReservation = FacilityChargeList.Where(c => c.IsSelected).ToList();
                            }
                            else
                            {
                                DistributeRelocationQuantityToAvailableQuants(FacilityChargeList, CurrentBookParamRelocation.InwardQuantity ?? 0);
                                ShowDialog(this, "SelectChargeForRelocationAutomaticDlg");
                                if (Dialog_Result.SelectedCommand == eMsgButton.OK)
                                {
                                    lotsForReservation = FacilityChargeList.Where(c => c.IsSelected).ToList();
                                }
                            }

                            if (!OnFacilityRelocationLotsSelected(booking, lotsForReservation))
                                return;
                        }

                        if (!needReservations
                            || (lotsForReservation != null && lotsForReservation.Any()))
                        {
                            MsgWithDetails msgDetails = ACPickingManager.CreateNewPicking(booking, acClassMethod, this.DatabaseApp, this.DatabaseApp.ContextIPlus, true, out picking, lotsForReservation);
                            if (msgDetails != null && msgDetails.MsgDetailsCount > 0)
                            {
                                await Messages.MsgAsync(msgDetails);
                                ClearBookingData();
                                ACUndoChanges();
                                return;
                            }
                            if (picking == null)
                            {
                                UndoSave();
                                ClearBookingData();
                                return;
                            }

                            await Save();

                            msgDetails = ACPickingManager.ValidateStart(this.DatabaseApp, this.DatabaseApp.ContextIPlus, picking, null, PARole.ValidationBehaviour.Strict, null, true);
                            if (!msgDetails.IsSucceded())
                            {
                                if (String.IsNullOrEmpty(msgDetails.Message))
                                {
                                    // Der Auftrag kann nicht gestartet werden weil:
                                    msgDetails.Message = Root.Environment.TranslateMessage(this, "Error50643");
                                }
                                await Messages.MsgAsync(msgDetails, Global.MsgResult.OK, eMsgButton.OK);
                                ClearBookingData();
                                return;
                            }
                            else if (msgDetails.HasWarnings())
                            {
                                if (String.IsNullOrEmpty(msgDetails.Message))
                                {
                                    //Möchten Sie den Auftrag wirklich starten? Es gibt nämlich folgende Probleme:
                                    msgDetails.Message = Root.Environment.TranslateMessage(this, "Question50108");
                                }
                                var userResult = await Messages.MsgAsync(msgDetails, Global.MsgResult.No, eMsgButton.YesNo);
                                if (userResult == Global.MsgResult.No || userResult == Global.MsgResult.Cancel)
                                    return;
                            }

                            Global.MsgResult openPicking = Global.MsgResult.No;
                            if (OpenPickingBeforeStart)
                            {
                                // Question50035: Do you want to open the picking order before starting the workflow?
                                openPicking = await Messages.QuestionAsync(this, "Question50106");
                            }

                            bool startWorkflow = true;
                            if (openPicking == Global.MsgResult.Yes)
                            {
                                PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
                                if (service != null)
                                {
                                    PAOrderInfo info = new PAOrderInfo();
                                    info.Entities.Add(
                                    new PAOrderInfoEntry()
                                    {
                                        EntityID = picking.PickingID,
                                        EntityName = Picking.ClassName
                                    });
                                    await service.ShowDialogOrder(this, info);
                                    if (info.DialogResult != null && info.DialogResult.SelectedCommand == eMsgButton.OK)
                                        startWorkflow = picking.PickingState != PickingStateEnum.WFActive;
                                }
                            }
                            if (startWorkflow)
                            {
                                StartWorkflow(acClassMethod, picking);
                                ClearBookingData();
                            }
                        }
                    }
                }
                else if (userQuestionAutomatic == Global.MsgResult.No)
                {
                    nonAutomaticRelocationWithQuantSelection = true;
                }
            }
            else
            {
                nonAutomaticRelocationWithQuantSelection = true;
            }

            if (nonAutomaticRelocationWithQuantSelection)
            {
                // doing direct relocation in case when Material facility management type is not FacilityChargeReservation
                bool doDirectRelocation =
                    CurrentFacility.Material == null
                    || CurrentFacility.Material.MDFacilityManagementType == null
                    || CurrentFacility.Material.MDFacilityManagementType.MDFacilityManagementTypeIndex != (short)FacilityManagementTypes.FacilityChargeReservation;
                if (doDirectRelocation)
                {
                    BookRelocation();
                    ClearBookingData();
                }
                else
                {
                    await BookRelocationManualWithQuantSelection(completeFacilityRelocation);
                    OnPropertyChanged(nameof(FacilityChargeList));
                    OnPropertyChanged(nameof(SelectedFacilityCharge));
                    ClearBookingData();
                }
            }
        }

        protected virtual bool OnFacilityRelocationLotsSelected(ACMethodBooking relocationBooking, List<FacilityCharge> lotsForReservation)
        {
            return true;
        }


        protected override bool BookRelocation()
        {
            ACMethodEventArgs result = ACFacilityManager.BookFacility(CurrentBookParamRelocation, this.DatabaseApp) as ACMethodEventArgs;
            if (!CurrentBookParamRelocation.ValidMessage.IsSucceded() || CurrentBookParamRelocation.ValidMessage.HasWarnings())
            {
                Messages.MsgAsync(CurrentBookParamRelocation.ValidMessage);
                return false;
            }
            else if (result.ResultState == Global.ACMethodResultState.Failed || result.ResultState == Global.ACMethodResultState.Notpossible)
            {
                if (String.IsNullOrEmpty(result.ValidMessage.Message))
                    result.ValidMessage.Message = result.ResultState.ToString();
                Messages.MsgAsync(result.ValidMessage);
                return false;
            }
            else
            {
                ClearBookingData();
                RefreshFacilityChargeList();
            }
            return true;
        }

        private async Task BookRelocationManualWithQuantSelection(bool completeFacilityRelocation)
        {
            List<FacilityCharge> lotsForReservation = null;
            Dialog_Result = new VBDialogResult();
            ResetFacilityChargeSelection();
            if (completeFacilityRelocation)
            {
                CompleteChargeSelection();
                lotsForReservation = FacilityChargeList.Where(c => c.IsSelected).ToList();
            }
            else
            {
                DistributeRelocationQuantityToAvailableQuants(FacilityChargeList, CurrentBookParamRelocation.InwardQuantity ?? 0);
                await ShowDialogAsync(this, "SelectChargeForRelocationDlg");
                if (Dialog_Result.SelectedCommand == eMsgButton.OK)
                {
                    lotsForReservation = FacilityChargeList.Where(c => c.IsSelected && c.RelocationQuantity > 0).ToList();
                }
            }

            if (lotsForReservation != null && lotsForReservation.Any())
            {
                BookRelocation(lotsForReservation);
            }
        }

        private bool BookRelocation(List<FacilityCharge> facilityCharges)
        {
            bool success = false;
            List<FacilityPreBooking> facilityPreBookings = new List<FacilityPreBooking>();
            if (facilityCharges.Any(c => c.IsSelected && c.RelocationQuantity > 0))
            {
                foreach (FacilityCharge facilityCharge in facilityCharges)
                {
                    if (facilityCharge.IsSelected && facilityCharge.RelocationQuantity > 0)
                    {
                        ACMethodBooking acMethodBooking = ACFacilityManager.ACUrlACTypeSignature("!" + GlobalApp.FBT_Relocation_FacilityCharge_Facility, gip.core.datamodel.Database.GlobalDatabase) as ACMethodBooking; // Immer Globalen context um Deadlock zu vermeiden 
                        acMethodBooking.OutwardFacilityCharge = facilityCharge;
                        acMethodBooking.InwardFacility = CurrentBookParamRelocation.InwardFacility;
                        acMethodBooking.OutwardQuantity = facilityCharge.RelocationQuantity;
                        acMethodBooking.InwardQuantity = facilityCharge.RelocationQuantity;
                        acMethodBooking.MDUnit = facilityCharge.MDUnit ?? facilityCharge.Material.BaseMDUnit;

                        string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(FacilityPreBooking), FacilityPreBooking.NoColumnName, FacilityPreBooking.FormatNewNo, this);
                        FacilityPreBooking facilityPreBooking = FacilityPreBooking.NewACObject(DatabaseApp, null, secondaryKey);
                        facilityPreBooking.ACMethodBooking = acMethodBooking;

                        facilityPreBookings.Add(facilityPreBooking);
                        DatabaseApp.FacilityPreBooking.Add(facilityPreBooking);
                    }
                }
            }

            MsgWithDetails msgWithDetails = DatabaseApp.ACSaveChanges();
            if (msgWithDetails == null || msgWithDetails.IsSucceded())
            {
                foreach (FacilityPreBooking facilityPreBooking in facilityPreBookings)
                {
                    ACMethodBooking mth = facilityPreBooking.ACMethodBooking.Clone() as ACMethodBooking;

                    // add BookFacilityWithRetry for case when FacilityCharge is blocked
                    ACMethodEventArgs resultBooking = ACFacilityManager.BookFacilityWithRetry(ref mth, DatabaseApp);

                    if (resultBooking.ResultState == Global.ACMethodResultState.Failed || resultBooking.ResultState == Global.ACMethodResultState.Notpossible)
                    {
                        string errorMessage = $"Error by processing relocation prebooking!";
                        Msg msgPrebooking = new Msg(errorMessage, this, eMsgLevel.Error, nameof(BSOFacilityBookCell), nameof(BookRelocation), 10);
                        Messages.LogMessageMsg(msgPrebooking);
                    }
                    else
                    {
                        // its ok
                    }
                }
            }
            else
            {
                Messages.MsgAsync(msgWithDetails);
                Messages.LogMessageMsg(msgWithDetails);
            }

            foreach (FacilityPreBooking facilityPreBooking in facilityPreBookings)
            {
                facilityPreBooking.DeleteACObject(DatabaseApp, false);
            }

            msgWithDetails = DatabaseApp.ACSaveChanges();

            if (msgWithDetails != null && !msgWithDetails.IsSucceded())
            {
                Messages.MsgAsync(msgWithDetails);
                Messages.LogMessageMsg(msgWithDetails);
            }

            return success;
        }

        private void ResetFacilityChargeSelection()
        {
            if (FacilityChargeList != null)
            {
                SelectAllFacilityCharges = false;
                foreach (FacilityCharge facilityCharge in FacilityChargeList)
                {
                    facilityCharge.RelocationQuantity = facilityCharge.AvailableQuantity;
                }
            }
        }


        /// <summary>
        /// Use booking mask relocation quantity and distribute it to 
        /// available quants
        /// </summary>
        /// <param name="quantity"></param>
        public void DistributeRelocationQuantityToAvailableQuants(IEnumerable<FacilityCharge> facilityCharges,double quantity)
        {
            double restQuantity = quantity;

            foreach (FacilityCharge facilityCharge in facilityCharges)
            {
                facilityCharge.InIsSelectedProcess = true;
            }

            foreach (FacilityCharge facilityCharge in facilityCharges)
            {
                if (Math.Abs(restQuantity) < 0.1)
                {
                    facilityCharge.IsSelected = false;
                    facilityCharge.RelocationQuantity = 0;
                }
                else
                {
                    if (restQuantity <= facilityCharge.AvailableQuantity)
                    {
                        facilityCharge.IsSelected = true;
                        facilityCharge.RelocationQuantity = restQuantity;
                        restQuantity = 0;
                    }
                    else
                    {
                        facilityCharge.IsSelected = true;
                        facilityCharge.RelocationQuantity = facilityCharge.AvailableQuantity;
                        restQuantity -= facilityCharge.RelocationQuantity;
                    }
                }
            }

            foreach (FacilityCharge facilityCharge in facilityCharges)
            {
                facilityCharge.InIsSelectedProcess = false;
            }
        }

        /// <summary>
        /// Changing quantity after showing quant dialog
        /// and redistribute quantity by user quant selection
        /// </summary>
        /// <param name="facilityChargeID"></param>
        /// <param name="isSelected"></param>
        /// <param name="quantity"></param>
        public void DistributeRelocationQuantOnSelection(Guid facilityChargeID, bool isSelected, double quantity)
        {
            double alreadySelectedQuantity =
                FacilityChargeList
                .Where(c => c.IsSelected && c.FacilityChargeID != facilityChargeID)
                .Select(c => c.RelocationQuantity)
                .DefaultIfEmpty()
                .Sum();

            double restQuantity = quantity - alreadySelectedQuantity;
            if (restQuantity < FacilityConst.C_ZeroCompare)
            {
                restQuantity = 0;
            }

            // handling calling client
            FacilityCharge selectedFacilityCharge = FacilityChargeList.Where(c => c.FacilityChargeID == facilityChargeID).FirstOrDefault();
            if (isSelected)
            {
                if (restQuantity <= selectedFacilityCharge.AvailableQuantity)
                {
                    selectedFacilityCharge.RelocationQuantity = restQuantity;
                    restQuantity = 0;
                }
                else
                {
                    selectedFacilityCharge.RelocationQuantity = selectedFacilityCharge.AvailableQuantity;
                    restQuantity -= selectedFacilityCharge.RelocationQuantity;
                }
            }

            List<FacilityCharge> notSelectedCharges = FacilityChargeList.Where(c => !c.IsSelected).ToList();
            foreach (FacilityCharge facilityCharge in notSelectedCharges)
            {
                facilityCharge.RelocationQuantity = 0;
            }

            if (restQuantity > FacilityConst.C_ZeroCompare)
            {
                List<FacilityCharge> selectedCharges = FacilityChargeList.Where(c => c.IsSelected && c.FacilityChargeID != facilityChargeID).ToList();
                foreach (FacilityCharge facilityCharge in selectedCharges)
                {
                    if (Math.Abs(restQuantity) < FacilityConst.C_ZeroCompare)
                    {
                        facilityCharge.IsSelected = false;
                        facilityCharge.RelocationQuantity = 0;
                    }
                    else
                    {
                        // have in mind maybe there is some other quantity
                        if ((facilityCharge.RelocationQuantity + restQuantity) <= facilityCharge.AvailableQuantity)
                        {
                            facilityCharge.RelocationQuantity += restQuantity;
                            restQuantity = 0;
                        }
                        else
                        {
                            double diff = facilityCharge.AvailableQuantity - facilityCharge.RelocationQuantity;
                            if(diff > FacilityConst.C_ZeroCompare)
                            {
                                facilityCharge.RelocationQuantity = diff;
                                restQuantity -= diff;
                            }
                        }
                    }
                }
            }
        }

        public void CompleteChargeSelection()
        {
            foreach (FacilityCharge facilityCharge in FacilityChargeList)
            {
                facilityCharge.IsSelected = true;
                facilityCharge.RelocationQuantity = facilityCharge.AvailableQuantity;
            }
        }

        public double GetSelectedFacilityChargeQuantity()
        {
            double quantity = 0;
            if (FacilityChargeList != null)
            {
                quantity = FacilityChargeList.Where(c => c.IsSelected).Select(c => c.RelocationQuantity).Sum();
            }
            return quantity;
        }

        public override bool IsPhysicalTransportPossible
        {
            get
            {
                return
                    ((CurrentBookParamRelocation != null
                        && CurrentBookParamRelocation.OutwardFacility != null
                        && CurrentBookParamRelocation.OutwardFacility.VBiFacilityACClassID.HasValue
                        && CurrentBookParamRelocation.InwardFacility != null
                        && CurrentBookParamRelocation.InwardFacility.VBiFacilityACClassID.HasValue)
                    || (CurrentBookParamInwardMovement != null
                        && CurrentBookParamInwardMovement.InwardFacility != null
                        && CurrentBookParamInwardMovement.InwardFacility.VBiFacilityACClassID.HasValue)
                  )
                  && HasRightsForPhysicalTransport;
            }
        }

        #endregion

        #endregion

        #region Freigabestatus (ReleaseStateFacility, ReleaseStateMaterial)
        /// <summary>
        /// Locks the facility.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Lock'}de{'Sperren'}", 706, true, Global.ACKinds.MSMethodPrePost, Description =
            "Locks the stock of the current bin (release state 'Locked'). Locked stock cannot be booked by other movements.")]
        public virtual void LockFacility()
        {
            if (!PreExecute("LockFacility")) return;
            CurrentBookParamReleaseAndLock.MDReleaseState = MDReleaseState.DefaultMDReleaseState(DatabaseApp, MDReleaseState.ReleaseStates.Locked);
            ACMethodEventArgs result = ACFacilityManager.BookFacility(CurrentBookParamReleaseAndLock, this.DatabaseApp) as ACMethodEventArgs;
            if (!CurrentBookParamReleaseAndLock.ValidMessage.IsSucceded() || CurrentBookParamReleaseAndLock.ValidMessage.HasWarnings())
                Messages.MsgAsync(CurrentBookParamReleaseAndLock.ValidMessage);
            else if (result.ResultState == Global.ACMethodResultState.Failed || result.ResultState == Global.ACMethodResultState.Notpossible)
            {
                if (String.IsNullOrEmpty(result.ValidMessage.Message))
                    result.ValidMessage.Message = result.ResultState.ToString();
                Messages.MsgAsync(result.ValidMessage);
            }
            else
            {
                ClearBookingData();
                RefreshFacilityChargeList();
            }
            PostExecute("LockFacility");
        }
        /// <summary>
        /// Determines whether [is enabled lock facility].
        /// </summary>
        /// <returns><c>true</c> if [is enabled lock facility]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledLockFacility()
        {
            if (CurrentFacility == null)
                return false;
            if (CurrentFacility.CurrentFacilityStock == null)
                return false;
            if (CurrentFacility.CurrentFacilityStock.MDReleaseState != null)
            {
                if (CurrentFacility.CurrentFacilityStock.MDReleaseState.MDReleaseStateIndex == (int)MDReleaseState.ReleaseStates.Locked)
                    return false;
            }

            CurrentBookParamReleaseAndLock.MDReleaseState = MDReleaseState.DefaultMDReleaseState(DatabaseApp, MDReleaseState.ReleaseStates.Locked);
            bool bRetVal = CurrentBookParamReleaseAndLock.IsEnabled();
            CurrentBookParamReleaseAndLock.MDReleaseState = null;
            UpdateBSOMsg();
            return bRetVal;
        }

        /// <summary>
        /// Locks the facility absolute.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Lock Absolute'}de{'Absolut sperren'}", 707, true, Global.ACKinds.MSMethodPrePost, Description =
            "Locks the stock of the current bin absolutely (release state 'AbsLocked'). An absolute lock may only be released again explicitly (Release Absolute).")]
        public virtual void LockFacilityAbsolute()
        {
            if (!PreExecute("LockFacilityAbsolute")) return;
            CurrentBookParamReleaseAndLock.MDReleaseState = MDReleaseState.DefaultMDReleaseState(DatabaseApp, MDReleaseState.ReleaseStates.AbsLocked);
            ACMethodEventArgs result = ACFacilityManager.BookFacility(CurrentBookParamReleaseAndLock, this.DatabaseApp) as ACMethodEventArgs;
            if (!CurrentBookParamReleaseAndLock.ValidMessage.IsSucceded() || CurrentBookParamReleaseAndLock.ValidMessage.HasWarnings())
                Messages.MsgAsync(CurrentBookParamReleaseAndLock.ValidMessage);
            else if (result.ResultState == Global.ACMethodResultState.Failed || result.ResultState == Global.ACMethodResultState.Notpossible)
            {
                if (String.IsNullOrEmpty(result.ValidMessage.Message))
                    result.ValidMessage.Message = result.ResultState.ToString();
                Messages.MsgAsync(result.ValidMessage);
            }
            else
            {
                ClearBookingData();
                RefreshFacilityChargeList();
            }
            PostExecute("LockFacilityAbsolute");
        }

        /// <summary>
        /// Determines whether [is enabled lock facility absolute].
        /// </summary>
        /// <returns><c>true</c> if [is enabled lock facility absolute]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledLockFacilityAbsolute()
        {
            if (CurrentFacility == null)
                return false;
            if (CurrentFacility.CurrentFacilityStock == null)
                return false;
            if (CurrentFacility.CurrentFacilityStock.MDReleaseState != null)
            {
                if (CurrentFacility.CurrentFacilityStock.MDReleaseState.MDReleaseStateIndex == (int)MDReleaseState.ReleaseStates.AbsLocked)
                    return false;
            }

            CurrentBookParamReleaseAndLock.MDReleaseState = MDReleaseState.DefaultMDReleaseState(DatabaseApp, MDReleaseState.ReleaseStates.AbsLocked);
            bool isEnabled = CurrentBookParamReleaseAndLock.IsEnabled();
            CurrentBookParamReleaseAndLock.MDReleaseState = null;
            UpdateBSOMsg();
            return isEnabled;
        }

        /// <summary>
        /// Releases the facility.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Unlock'}de{'Freigeben'}", 708, true, Global.ACKinds.MSMethodPrePost, Description =
            "Releases the stock of the current bin (release state 'Free').")]
        public virtual void ReleaseFacility()
        {
            if (!PreExecute("ReleaseFacility")) return;
            CurrentBookParamReleaseAndLock.MDReleaseState = MDReleaseState.DefaultMDReleaseState(DatabaseApp, MDReleaseState.ReleaseStates.Free);
            ACMethodEventArgs result = ACFacilityManager.BookFacility(CurrentBookParamReleaseAndLock, this.DatabaseApp) as ACMethodEventArgs;
            if (!CurrentBookParamReleaseAndLock.ValidMessage.IsSucceded() || CurrentBookParamReleaseAndLock.ValidMessage.HasWarnings())
                Messages.MsgAsync(CurrentBookParamReleaseAndLock.ValidMessage);
            else if (result.ResultState == Global.ACMethodResultState.Failed || result.ResultState == Global.ACMethodResultState.Notpossible)
            {
                if (String.IsNullOrEmpty(result.ValidMessage.Message))
                    result.ValidMessage.Message = result.ResultState.ToString();
                Messages.MsgAsync(result.ValidMessage);
            }
            else
            {
                ClearBookingData();
                RefreshFacilityChargeList();
            }
            PostExecute("ReleaseFacility");
        }

        /// <summary>
        /// Determines whether [is enabled release facility].
        /// </summary>
        /// <returns><c>true</c> if [is enabled release facility]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledReleaseFacility()
        {
            if (CurrentFacility == null)
                return false;
            if (CurrentFacility.CurrentFacilityStock == null)
                return false;
            if (CurrentFacility.CurrentFacilityStock.MDReleaseState != null)
            {
                if (CurrentFacility.CurrentFacilityStock.MDReleaseState.MDReleaseStateIndex == (int)MDReleaseState.ReleaseStates.Free)
                    return false;
            }

            CurrentBookParamReleaseAndLock.MDReleaseState = MDReleaseState.DefaultMDReleaseState(DatabaseApp, MDReleaseState.ReleaseStates.Free);
            bool isEnabled = CurrentBookParamReleaseAndLock.IsEnabled();
            CurrentBookParamReleaseAndLock.MDReleaseState = null;
            UpdateBSOMsg();
            return isEnabled;
        }

        /// <summary>
        /// Releases the facility absolute.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Release Absolute'}de{'Absolut freigeben'}", 709, true, Global.ACKinds.MSMethodPrePost, Description =
            "Releases the absolutely locked stock of the current bin (release state 'AbsFree').")]
        public virtual void ReleaseFacilityAbsolute()
        {
            if (!PreExecute("ReleaseFacilityAbsolute")) return;
            CurrentBookParamReleaseAndLock.MDReleaseState = MDReleaseState.DefaultMDReleaseState(DatabaseApp, MDReleaseState.ReleaseStates.AbsFree);
            ACMethodEventArgs result = ACFacilityManager.BookFacility(CurrentBookParamReleaseAndLock, this.DatabaseApp) as ACMethodEventArgs;
            if (!CurrentBookParamReleaseAndLock.ValidMessage.IsSucceded() || CurrentBookParamReleaseAndLock.ValidMessage.HasWarnings())
                Messages.MsgAsync(CurrentBookParamReleaseAndLock.ValidMessage);
            else if (result.ResultState == Global.ACMethodResultState.Failed || result.ResultState == Global.ACMethodResultState.Notpossible)
            {
                if (String.IsNullOrEmpty(result.ValidMessage.Message))
                    result.ValidMessage.Message = result.ResultState.ToString();
                Messages.MsgAsync(result.ValidMessage);
            }
            else
            {
                ClearBookingData();
                RefreshFacilityChargeList();
            }
            PostExecute("ReleaseFacilityAbsolute");
        }
        /// <summary>
        /// Determines whether [is enabled release facility absolute].
        /// </summary>
        /// <returns><c>true</c> if [is enabled release facility absolute]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledReleaseFacilityAbsolute()
        {
            if (CurrentFacility == null)
                return false;
            if (CurrentFacility.CurrentFacilityStock == null)
                return false;
            if (CurrentFacility.CurrentFacilityStock.MDReleaseState != null)
            {
                if (CurrentFacility.CurrentFacilityStock.MDReleaseState.MDReleaseStateIndex == (int)MDReleaseState.ReleaseStates.AbsFree)
                    return false;
            }

            CurrentBookParamReleaseAndLock.MDReleaseState = MDReleaseState.DefaultMDReleaseState(DatabaseApp, MDReleaseState.ReleaseStates.AbsFree);
            bool isEnabled = CurrentBookParamReleaseAndLock.IsEnabled();
            CurrentBookParamReleaseAndLock.MDReleaseState = null;
            UpdateBSOMsg();
            return isEnabled;
        }
        #endregion

        #region Nicht verfügbar (NotAvailable, Available, NotAvailableMaterial, AvailableMaterial)
        /// <summary>
        /// Nots the available facility.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Silo empty'}de{'Silo leer'}", 710, true, Global.ACKinds.MSMethodPrePost, Description =
            "Marks the current bin as 'not available' (zero stock state SetNotAvailable), e.g. a silo that is physically empty although the booked stock is not zero.")]
        public virtual void NotAvailableFacility()
        {
            if (!PreExecute()) return;
            CurrentBookParamNotAvailable.MDZeroStockState = MDZeroStockState.DefaultMDZeroStockState(DatabaseApp, MDZeroStockState.ZeroStockStates.SetNotAvailable);
            ACMethodEventArgs result = ACFacilityManager.BookFacility(CurrentBookParamNotAvailable, this.DatabaseApp) as ACMethodEventArgs;
            if (!CurrentBookParamNotAvailable.ValidMessage.IsSucceded() || CurrentBookParamNotAvailable.ValidMessage.HasWarnings())
                Messages.MsgAsync(CurrentBookParamNotAvailable.ValidMessage);
            else if (result.ResultState == Global.ACMethodResultState.Failed || result.ResultState == Global.ACMethodResultState.Notpossible)
            {
                if (String.IsNullOrEmpty(result.ValidMessage.Message))
                    result.ValidMessage.Message = result.ResultState.ToString();
                Messages.MsgAsync(result.ValidMessage);
            }
            else
            {
                ClearBookingData();
                RefreshFacilityChargeList();
            }
            PostExecute();
        }

        /// <summary>
        /// Determines whether [is enabled not available facility].
        /// </summary>
        /// <returns><c>true</c> if [is enabled not available facility]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledNotAvailableFacility()
        {
            if (CurrentFacility == null)
                return false;
            bool isEnabled = !CurrentFacility.NotAvailable;
            if (isEnabled)
            {
                CurrentBookParamNotAvailable.MDZeroStockState = MDZeroStockState.DefaultMDZeroStockState(DatabaseApp, MDZeroStockState.ZeroStockStates.SetNotAvailable);
                isEnabled = CurrentBookParamNotAvailable.IsEnabled();
                CurrentBookParamNotAvailable.MDZeroStockState = MDZeroStockState.DefaultMDZeroStockState(DatabaseApp, MDZeroStockState.ZeroStockStates.Off);
                UpdateBSOMsg();
            }
            return isEnabled;
        }

        /// <summary>
        /// Availables the facility.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Silo not empty'}de{'Silo nicht leer'}", 711, true, Global.ACKinds.MSMethodPrePost, Description =
            "Resets the 'not available' state of the current bin. After a confirmation question the last stock can be restored (RestoreQuantityIfNotAvailable) or the state is reset without restoring the quantity.")]
        public virtual async void AvailableFacility()
        {
            if (!PreExecute()) return;

            //Question50097: Do you want to restore a last stock?
            if (await Messages.QuestionAsync(this, "Question50098") == Global.MsgResult.Yes)
            {
                CurrentBookParamNotAvailable.MDZeroStockState = MDZeroStockState.DefaultMDZeroStockState(DatabaseApp, MDZeroStockState.ZeroStockStates.RestoreQuantityIfNotAvailable);
            }
            else
            {
                CurrentBookParamNotAvailable.MDZeroStockState = MDZeroStockState.DefaultMDZeroStockState(DatabaseApp, MDZeroStockState.ZeroStockStates.ResetIfNotAvailableFacility);
            }

            ACMethodEventArgs result = ACFacilityManager.BookFacility(CurrentBookParamNotAvailable, this.DatabaseApp) as ACMethodEventArgs;
            if (!CurrentBookParamNotAvailable.ValidMessage.IsSucceded() || CurrentBookParamNotAvailable.ValidMessage.HasWarnings())
                await Messages.MsgAsync(CurrentBookParamNotAvailable.ValidMessage);
            else if (result.ResultState == Global.ACMethodResultState.Failed || result.ResultState == Global.ACMethodResultState.Notpossible)
            {
                if (String.IsNullOrEmpty(result.ValidMessage.Message))
                    result.ValidMessage.Message = result.ResultState.ToString();
                await Messages.MsgAsync(result.ValidMessage);
            }
            else
            {
                ClearBookingData();
                RefreshFacilityChargeList();
            }
            PostExecute();
        }

        /// <summary>
        /// Determines whether [is enabled available facility].
        /// </summary>
        /// <returns><c>true</c> if [is enabled available facility]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledAvailableFacility()
        {
            if (CurrentFacility == null)
                return false;
            bool isEnabled = CurrentFacility.NotAvailable;
            if (isEnabled)
            {
                CurrentBookParamNotAvailable.MDZeroStockState = MDZeroStockState.DefaultMDZeroStockState(DatabaseApp, MDZeroStockState.ZeroStockStates.ResetIfNotAvailableFacility);
                isEnabled = CurrentBookParamNotAvailable.IsEnabled();
                CurrentBookParamNotAvailable.MDZeroStockState = MDZeroStockState.DefaultMDZeroStockState(DatabaseApp, MDZeroStockState.ZeroStockStates.Off);
                UpdateBSOMsg();
            }
            return isEnabled;
        }

        //[ACMethodCommand(Facility.ClassName, "en{'Restore last quants'}de{'Letzte Quanten wiederherstellen'}", 711, true, Global.ACKinds.MSMethodPrePost)]
        //public virtual void AvailableLastQuants()
        //{
        //    CurrentBookParamNotAvailable.MDZeroStockState = MDZeroStockState.DefaultMDZeroStockState(DatabaseApp, MDZeroStockState.ZeroStockStates.ResetIfNotAvailableFacility);

        //    ACMethodEventArgs result = ACFacilityManager.BookFacility(CurrentBookParamNotAvailable, this.DatabaseApp) as ACMethodEventArgs;

        //    ClearBookingData();

        //    //FacilityBooking fb = DatabaseApp.FacilityBooking.Include(c => c.FacilityBookingCharge_FacilityBooking)
        //    //                                                .Where(c => c.InwardFacilityID == CurrentFacility.FacilityID
        //    //                                                         && c.FacilityBookingTypeIndex == (short)GlobalApp.FacilityBookingType.ZeroStock_Facility_BulkMaterial)
        //    //                                                .OrderByDescending(c => c.InsertDate)
        //    //                                                .FirstOrDefault();
        //    //if (fb == null)
        //    //    return;

        //    //FacilityBookingCharge[] charges = fb.FacilityBookingCharge_FacilityBooking.ToArray();

        //    //bool bookLastQuantity = false;

        //    ////Question50097: Do you want to restore a last stock?
        //    //if (Messages.Question(this, "Question50097") == Global.MsgResult.Yes)
        //    //{
        //    //    bookLastQuantity = true;
        //    //}

        //    //foreach (FacilityBookingCharge fbc in charges)
        //    //{
        //    //    FacilityCharge fc = fbc.InwardFacilityCharge;
        //    //    if (fc == null)
        //    //        continue;

        //    //    if (!bookLastQuantity)
        //    //    {
        //    //        fc.NotAvailable = false;
        //    //    }
        //    //    else
        //    //    {
        //    //        ClearBookingData();

        //    //        CurrentBookParamInwardMovement.InwardFacilityCharge = fc;
        //    //        CurrentBookParamInwardMovement.InwardQuantity = fbc.InwardQuantity * -1;

        //    //        BookInwardFacilityMovement();
        //    //    }
        //    //}

        //    //Save();

        //    OnPropertyChanged(nameof(CurrentFacility));
        //    OnPropertyChanged(nameof(FacilityChargeList));
        //}

        //public bool IsEnabledAvailableLastQuants()
        //{
        //    if (CurrentFacility == null)
        //        return false;
        //    bool isEnabled = CurrentFacility.NotAvailable;

        //    return isEnabled;
        //}

        #endregion

        #region Abgleich Lagerplatz
        /// <summary>
        /// Starts the facility adjust.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Adjust Storage Bin'}de{'Abgleich Lagerplatz'}", 712, true, Global.ACKinds.MSMethodPrePost, Description =
            "Starts the stock adjustment (matching) of the current bin: compares the booked stock with the actual stock and books the difference.")]
        public virtual void StartFacilityAdjust()
        {
            // Starte Hintergrundthread
            if (!PreExecute()) return;
            ACMethodEventArgs result = ACFacilityManager.BookFacility(CurrentBookParamMatching, this.DatabaseApp) as ACMethodEventArgs;
            if (!CurrentBookParamMatching.ValidMessage.IsSucceded() || CurrentBookParamMatching.ValidMessage.HasWarnings())
                Messages.MsgAsync(CurrentBookParamMatching.ValidMessage);
            else if (result.ResultState == Global.ACMethodResultState.Failed || result.ResultState == Global.ACMethodResultState.Notpossible)
            {
                if (String.IsNullOrEmpty(result.ValidMessage.Message))
                    result.ValidMessage.Message = result.ResultState.ToString();
                Messages.MsgAsync(result.ValidMessage);
            }
            else
            {
                ClearBookingData();
                RefreshFacilityChargeList();
            }
            PostExecute();
        }

        /// <summary>
        /// Determines whether [is enabled start facility adjust].
        /// </summary>
        /// <returns><c>true</c> if [is enabled start facility adjust]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledStartFacilityAdjust()
        {
            if (CurrentFacility == null)
                return false;
            return CurrentBookParamMatching.IsEnabled();
        }

        #endregion

        #region Materialneuzuordnung (Reassignment)
        /// <summary>
        /// Facilities the relocation.
        /// </summary>
        [ACMethodCommand(Facility.ClassName, "en{'Reassign Material'}de{'Material neu zuordnen'}", 713, true, Global.ACKinds.MSMethodPrePost, Description =
            "Reassigns the material (and optionally the partslist) of the stock of the current bin with the parameters from CurrentBookParamReassignMat (InwardMaterial/InwardPartslist).")]
        public virtual void FacilityReassign()
        {
            if (!PreExecute()) return;
            ACMethodEventArgs result = ACFacilityManager.BookFacility(CurrentBookParamReassignMat, this.DatabaseApp) as ACMethodEventArgs;
            if (!CurrentBookParamReassignMat.ValidMessage.IsSucceded() || CurrentBookParamReassignMat.ValidMessage.HasWarnings())
                Messages.MsgAsync(CurrentBookParamReassignMat.ValidMessage);
            else if (result.ResultState == Global.ACMethodResultState.Failed || result.ResultState == Global.ACMethodResultState.Notpossible)
            {
                if (String.IsNullOrEmpty(result.ValidMessage.Message))
                    result.ValidMessage.Message = result.ResultState.ToString();
                Messages.MsgAsync(result.ValidMessage);
            }
            else
            {
                ClearBookingData();
                RefreshFacilityChargeList();
            }
            PostExecute();
        }

        /// <summary>
        /// Determines whether [is enabled facility relocation].
        /// </summary>
        /// <returns><c>true</c> if [is enabled facility relocation]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledFacilityReassign()
        {
            bool bRetVal = CurrentBookParamReassignMat.IsEnabled();
            UpdateBSOMsg();
            return bRetVal;
        }
        #endregion

        /// <summary>
        /// Updates the BSO MSG.
        /// </summary>
        private void UpdateBSOMsg()
        {
            // TODO: Bei BSOFacilityBookCharge die Methode UpdateBSOMsg implementieren
            if (CurrentBookParam == null)
                return;
            if (!CurrentBookParam.ValidMessage.IsSucceded() || CurrentBookParam.ValidMessage.HasWarnings())
            {
                if (!BSOMsg.IsEqual(CurrentBookParam.ValidMessage))
                {
                    BSOMsg.UpdateFrom(CurrentBookParam.ValidMessage);
                }
            }
            else
            {
                if (BSOMsg.MsgDetailsCount > 0)
                    BSOMsg.ClearMsgDetails();
            }
        }

        #region Dialog
        public bool DialogResult
        {
            get;
            set;
        }

        [ACMethodInfo("Dialog", "en{'Dialog Facility'}de{'Dialog Zelle'}", (short)MISort.QueryPrintDlg, Description =
            "Opens this BSO as a dialog for the given bin number: filters the search list to this bin, shows the FacilityBookDialog and stops the component after closing. Used by other modules to show a bin.")]
        public async Task ShowDialogFacility(string facilityNo)
        {
            if (AccessPrimary == null)
                return;
            //AccessPrimary.NavACQueryDefinition.SearchWord = facilityNo;
            ACFilterItem filterItem = AccessPrimary.NavACQueryDefinition.ACFilterColumns.Where(c => c.PropertyName == "FacilityNo").FirstOrDefault();
            if (filterItem == null)
            {
                filterItem = new ACFilterItem(Global.FilterTypes.filter, nameof(Facility.FacilityNo), Global.LogicalOperators.contains, Global.Operators.and, facilityNo, false);
                AccessPrimary.NavACQueryDefinition.ACFilterColumns.Insert(0, filterItem);
            }
            else
                filterItem.SearchWord = facilityNo;

            this.Search();
            await ShowDialogAsync(this, "FacilityBookDialog");
            await this.ParentACComponent.StopComponent(this);
        }

        [ACMethodCommand("Dialog", Const.Ok, (short)MISort.Okay, Description =
            "Closes the facility dialog with OK (DialogResult = true).")]
        public void DialogOK()
        {
            DialogResult = true;
            CloseTopDialog();
        }

        [ACMethodCommand("Dialog", Const.Cancel, (short)MISort.Cancel, Description =
            "Closes the facility dialog with Cancel (DialogResult = false).")]
        public void DialogCancel()
        {
            DialogResult = false;
            CloseTopDialog();
        }

        [ACMethodInfo("Dialog", "en{'Dialog lot overview'}de{'Dialog Losübersicht'}", (short)MISort.QueryPrintDlg + 1, Description =
            "Opens this BSO as a dialog for the bin of the given order info entry (entity 'Facility'). Used when other modules navigate to a bin.")]
        public virtual async Task ShowDialogOrderInfo(PAOrderInfo paOrderInfo)
        {
            if (AccessPrimary == null || paOrderInfo == null)
                return;

            PAOrderInfoEntry entityInfo = paOrderInfo.Entities.Where(c => c.EntityName == nameof(Facility)).FirstOrDefault();
            if (entityInfo == null)
                return;

            Facility facility = this.DatabaseApp.Facility.Where(c => c.FacilityID == entityInfo.EntityID).FirstOrDefault();
            if (facility == null)
                return;

            await ShowDialogFacility(facility.FacilityNo);
        }
        #endregion

        #region Dialog Navigate

        [ACMethodInteraction("", ConstApp.ShowProdOrder, 780, true, nameof(SelectedFacilityCharge), Description =
            "Opens the production order to which the selected quant belongs (enabled only if the quant has a final position).")]
        public void NavigateToOrder()
        {
            if (!IsEnabledNavigateToOrder())
                return;

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo();
                info.Entities.Add(new PAOrderInfoEntry(nameof(ProdOrderPartslistPos), SelectedFacilityCharge.FinalPositionFromFbc.ProdOrderPartslistPosID));
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledNavigateToOrder()
        {
            if (SelectedFacilityCharge != null && SelectedFacilityCharge.FinalPositionFromFbc != null)
                return true;
            return false;
        }

        [ACMethodInteraction(nameof(NavigateToFacilityCharge), "en{'Manage Quant'}de{'Quant verwalten'}", 781, true, nameof(SelectedFacilityCharge), Description =
            "Opens the quant management dialog for the selected quant (with bin, material and lot).")]
        public void NavigateToFacilityCharge()
        {
            if (!IsEnabledNavigateToFacilityCharge())
            {
                return;
            }

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo();
                info.Entities.Add(new PAOrderInfoEntry(nameof(FacilityCharge), SelectedFacilityCharge.FacilityChargeID));
                info.Entities.Add(new PAOrderInfoEntry(nameof(Facility), SelectedFacilityCharge.FacilityID));
                info.Entities.Add(new PAOrderInfoEntry(nameof(Material), SelectedFacilityCharge.MaterialID));

                if (SelectedFacilityCharge.FacilityLotID != null)
                {
                    info.Entities.Add(new PAOrderInfoEntry(nameof(FacilityLot), SelectedFacilityCharge.FacilityLotID ?? Guid.Empty));
                }

                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledNavigateToFacilityCharge()
        {
            return SelectedFacilityCharge != null;
        }


        [ACMethodInteraction("", "en{'Show Bin Stock and History'}de{'Zeige Behälterbestand und Historie'}", 782, true, nameof(SelectedFacility), Description =
            "Opens the bin stock and history overview for the selected bin.")]
        public void NavigateToFacilityOverview()
        {
            if (!IsEnabledNavigateToFacilityOverview())
                return;

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo() { DialogSelectInfo = 1 };
                info.Entities.Add(new PAOrderInfoEntry(nameof(Facility), SelectedFacility.FacilityID));
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledNavigateToFacilityOverview()
        {
            if (SelectedFacility != null && SelectedFacility.MDFacilityType.FacilityType == FacilityTypesEnum.StorageBinContainer)
                return true;
            return false;
        }

        [ACMethodInteraction("", "en{'Manage Lot/Batch'}de{'Verwalte Los/Charge'}", 783, true, nameof(SelectedFacilityCharge), Description =
            "Opens the lot/batch management dialog for the lot of the selected quant.")]
        public void NavigateToFacilityLot()
        {
            if (!IsEnabledNavigateToFacilityLot())
                return;

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo();
                info.Entities.Add(new PAOrderInfoEntry(nameof(FacilityLot), SelectedFacilityCharge.FacilityLotID ?? Guid.Empty));
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledNavigateToFacilityLot()
        {
            if (SelectedFacilityCharge != null && SelectedFacilityCharge.FacilityLot != null)
                return true;
            return false;
        }

        [ACMethodInteraction("", "en{'Show Lot Stock and History'}de{'Zeige Losbestand und Historie'}", 784, true, nameof(SelectedFacilityCharge), Description =
            "Opens the lot stock and history overview for the lot of the selected quant.")]
        public void NavigateToFacilityLotOverview()
        {
            if (!IsEnabledNavigateToFacilityLotOverview())
                return;

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo() { DialogSelectInfo = 1 };
                info.Entities.Add(new PAOrderInfoEntry(nameof(FacilityLot), SelectedFacilityCharge.FacilityLotID ?? Guid.Empty));
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledNavigateToFacilityLotOverview()
        {
            if (SelectedFacilityCharge != null && SelectedFacilityCharge.FacilityLot != null)
                return true;
            return false;
        }

        [ACMethodInteraction("", "en{'Show Material Stock and History'}de{'Zeige Materialbestand und Historie'}", 785, true, nameof(SelectedFacilityCharge), Description =
            "Opens the material stock and history overview for the material of the selected quant.")]
        public void NavigateToMaterialOverview()
        {
            if (!IsEnabledNavigateToMaterialOverview())
                return;

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo() { DialogSelectInfo = 1 };
                info.Entities.Add(new PAOrderInfoEntry(nameof(Material), SelectedFacilityCharge.MaterialID));
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledNavigateToMaterialOverview()
        {
            if (SelectedFacilityCharge != null && SelectedFacilityCharge.Material != null)
                return true;
            return false;
        }
        #endregion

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
        [ACMethodInfo(Facility.ClassName, "en{'Activate'}de{'Aktivieren'}", 9999, true, Global.ACKinds.MSMethodPrePost, Description =
            "Called when a tab item is activated. Sets CurrentBookParam to the booking parameters of the activated posting tab (inward, outward, relocation, release/lock, availability or reassignment).")]
        public void OnActivate(string page)
        {
            if (!PreExecute())
                return;
            if (page == "ActivateInwardMovement" || page == "InwardBookingTab" || page == "*InwardBookingTab")
            {
                CurrentBookParam = CurrentBookParamInwardMovement;
            }
            else if (page == "ActivateOutwardMovement" || page == "OutwardBookingTab" || page == "*OutwardBookingTab")
            {
                CurrentBookParam = CurrentBookParamOutwardMovement;
            }
            else if (page == "ActivateRelocation" || page == "RelocationTab" || page == "*RelocationTab")
            {
                CurrentBookParam = CurrentBookParamRelocation;
            }
            else if (page == "ActivateReleaseAndLock" || page == "ReleaseAndLockTab" || page == "*ReleaseAndLockTab")
            {
                CurrentBookParam = CurrentBookParamReleaseAndLock;
            }
            else if (page == "ActivateNotAvailable" || page == "AvailabilityTab" || page == "*AvailabilityTab")
            {
                CurrentBookParam = CurrentBookParamNotAvailable;
            }
            else if (page == "ActivateReassignMat" || page == "ReassignTab" || page == "*ReassignTab")
            {
                CurrentBookParam = CurrentBookParamReassignMat;
            }
            PostExecute();
        }

        /// <summary>
        /// BSOs the facility book cell_ on value changed.
        /// </summary>
        /// <param name="dataContent">Content of the data.</param>
        void BSOFacilityBookCell_OnValueChanged(string dataContent)
        {
            if (dataContent == nameof(CurrentFacility) + "." + nameof(CurrentFacility.Material))
            {
                //CurrentFacility.Partslist = null;
                //OnPropertyChanged("PartslistList");
                //OnPropertyChanged("FacilityLotList");
            }
        }

        bool? _CheckIsDischargingActiveToFacility = null;
        /// <summary>
        /// Gets a value indicating whether this instance is enabled material.
        /// </summary>
        /// <value><c>true</c> if this instance is enabled material; otherwise, <c>false</c>.</value>
        public bool IsEnabledMaterial
        {
            get
            {
                if (FacilityChargeList == null)
                    return true;
                if (FacilityChargeList.Any())
                    return false;
                CheckDischarging();
                return !_CheckIsDischargingActiveToFacility.Value;
            }
        }

        /// <summary>
        /// Gets a value indicating whether this instance is enabled partslist.
        /// </summary>
        /// <value><c>true</c> if this instance is enabled partslist; otherwise, <c>false</c>.</value>
        public bool IsEnabledPartslist
        {
            get
            {
                if (CurrentFacility == null)
                    return false;
                if (CurrentFacility.Material == null)
                    return false;
                CheckDischarging();
                return !_CheckIsDischargingActiveToFacility.Value;
            }
        }

        private void CheckDischarging()
        {
            if (!_CheckIsDischargingActiveToFacility.HasValue)
            {
                _CheckIsDischargingActiveToFacility = false;
                if (CurrentFacility != null && CurrentFacility.FacilityACClass != null)
                {
                    string url = CurrentFacility.FacilityACClass.GetACUrlComponent();
                    if (!String.IsNullOrEmpty(url))
                    {
                        object result = ACUrlCommand(url + "!" + nameof(mes.processapplication.PAMSilo.IsDischargingToThisSiloActive), null);
                        if (result != null
                            && result is string[]
                            && (result as string[]).Any())
                        {
                            _CheckIsDischargingActiveToFacility = true;
                        }
                    }
                }
            }
        }

        #endregion

        #region Execute-Helper-Handlers

        protected override bool HandleExecuteACMethod(out object result, AsyncMethodInvocationMode invocationMode, string acMethodName, core.datamodel.ACClassMethod acClassMethod, params object[] acParameter)
        {
            result = null;
            switch (acMethodName)
            {
                case nameof(AddFacilityMaterial):
                    AddFacilityMaterial();
                    return true;
                case nameof(AvailableFacility):
                    AvailableFacility();
                    return true;
                case nameof(ClearBookingData):
                    ClearBookingData();
                    return true;
                case nameof(CompleteFacilityRelocation):
                    _ = CompleteFacilityRelocation();
                    return true;
                case nameof(DeleteFacilityMaterial):
                    DeleteFacilityMaterial();
                    return true;
                case nameof(DialogCancel):
                    DialogCancel();
                    return true;
                case nameof(DialogOK):
                    DialogOK();
                    return true;
                case nameof(DlgSelectChargeCancel):
                    DlgSelectChargeCancel();
                    return true;
                case nameof(DlgSelectChargeOk):
                    DlgSelectChargeOk();
                    return true;
                case nameof(FacilityReassign):
                    FacilityReassign();
                    return true;
                case nameof(FacilityRelocation):
                    _ = FacilityRelocation();
                    return true;
                case nameof(InwardFacilityLotGenerateDlg):
                    _ = InwardFacilityLotGenerateDlg();
                    return true;
                case nameof(InwardFacilityMovement):
                    result = InwardFacilityMovement();
                    return true;
                case nameof(IsEnabledAddFacilityMaterial):
                    result = IsEnabledAddFacilityMaterial();
                    return true;
                case nameof(IsEnabledAvailableFacility):
                    result = IsEnabledAvailableFacility();
                    return true;
                case nameof(IsEnabledClearBookingData):
                    result = IsEnabledClearBookingData();
                    return true;
                case nameof(IsEnabledCompleteFacilityRelocation):
                    result = IsEnabledCompleteFacilityRelocation();
                    return true;
                case nameof(IsEnabledDeleteFacilityMaterial):
                    result = IsEnabledDeleteFacilityMaterial();
                    return true;
                case nameof(IsEnabledDlgSelectChargeCancel):
                    result = IsEnabledDlgSelectChargeCancel();
                    return true;
                case nameof(IsEnabledDlgSelectChargeOk):
                    result = IsEnabledDlgSelectChargeOk();
                    return true;
                case nameof(IsEnabledFacilityReassign):
                    result = IsEnabledFacilityReassign();
                    return true;
                case nameof(IsEnabledFacilityRelocation):
                    result = IsEnabledFacilityRelocation();
                    return true;
                case nameof(IsEnabledInwardFacilityMovement):
                    result = IsEnabledInwardFacilityMovement();
                    return true;
                case nameof(IsEnabledLoad):
                    result = IsEnabledLoad();
                    return true;
                case nameof(IsEnabledLockFacility):
                    result = IsEnabledLockFacility();
                    return true;
                case nameof(IsEnabledLockFacilityAbsolute):
                    result = IsEnabledLockFacilityAbsolute();
                    return true;
                case nameof(IsEnabledNavigateToFacilityCharge):
                    result = IsEnabledNavigateToFacilityCharge();
                    return true;
                case nameof(IsEnabledNavigateToFacilityLot):
                    result = IsEnabledNavigateToFacilityLot();
                    return true;
                case nameof(IsEnabledNavigateToFacilityLotOverview):
                    result = IsEnabledNavigateToFacilityLotOverview();
                    return true;
                case nameof(IsEnabledNavigateToFacilityOverview):
                    result = IsEnabledNavigateToFacilityOverview();
                    return true;
                case nameof(IsEnabledNavigateToMaterialOverview):
                    result = IsEnabledNavigateToMaterialOverview();
                    return true;
                case nameof(IsEnabledNavigateToOrder):
                    result = IsEnabledNavigateToOrder();
                    return true;
                case nameof(IsEnabledNotAvailableFacility):
                    result = IsEnabledNotAvailableFacility();
                    return true;
                case nameof(IsEnabledOutwardFacilityMovement):
                    result = IsEnabledOutwardFacilityMovement();
                    return true;
                case nameof(IsEnabledReleaseFacility):
                    result = IsEnabledReleaseFacility();
                    return true;
                case nameof(IsEnabledReleaseFacilityAbsolute):
                    result = IsEnabledReleaseFacilityAbsolute();
                    return true;
                case nameof(IsEnabledSave):
                    result = IsEnabledSave();
                    return true;
                case nameof(IsEnabledStartFacilityAdjust):
                    result = IsEnabledStartFacilityAdjust();
                    return true;
                case nameof(IsEnabledUndoSave):
                    result = IsEnabledUndoSave();
                    return true;
                case nameof(Load):
                    Load(acParameter.Count() == 1 ? (System.Boolean)acParameter[0] : false);
                    return true;
                case nameof(LockFacility):
                    LockFacility();
                    return true;
                case nameof(LockFacilityAbsolute):
                    LockFacilityAbsolute();
                    return true;
                case nameof(NavigateToFacilityCharge):
                    NavigateToFacilityCharge();
                    return true;
                case nameof(NavigateToFacilityLot):
                    NavigateToFacilityLot();
                    return true;
                case nameof(NavigateToFacilityLotOverview):
                    NavigateToFacilityLotOverview();
                    return true;
                case nameof(NavigateToFacilityOverview):
                    NavigateToFacilityOverview();
                    return true;
                case nameof(NavigateToMaterialOverview):
                    NavigateToMaterialOverview();
                    return true;
                case nameof(NavigateToOrder):
                    NavigateToOrder();
                    return true;
                case nameof(NotAvailableFacility):
                    NotAvailableFacility();
                    return true;
                case nameof(OnActivate):
                    OnActivate((System.String)acParameter[0]);
                    return true;
                case nameof(OutwardFacilityMovement):
                    OutwardFacilityMovement();
                    return true;
                case nameof(ReleaseFacility):
                    ReleaseFacility();
                    return true;
                case nameof(ReleaseFacilityAbsolute):
                    ReleaseFacilityAbsolute();
                    return true;
                case nameof(Save):
                    _ = Save();
                    return true;
                case nameof(Search):
                    Search();
                    return true;
                case nameof(ShowDialogFacility):
                    result = ShowDialogFacility((System.String)acParameter[0]);
                    return true;
                case nameof(ShowDialogOrderInfo):
                    result = ShowDialogOrderInfo((gip.core.autocomponent.PAOrderInfo)acParameter[0]);
                    return true;
                case nameof(StartFacilityAdjust):
                    StartFacilityAdjust();
                    return true;
                case nameof(UndoSave):
                    UndoSave();
                    return true;
            }
            return base.HandleExecuteACMethod(out result, invocationMode, acMethodName, acClassMethod, acParameter);
        }

        public override IEnumerable<string> GetPropsToObserveForIsEnabled(string acMethodName)
        {
            switch (acMethodName)
            {
                // General operations
                case nameof(Save):
                case nameof(IsEnabledSave):
                case nameof(UndoSave):
                case nameof(IsEnabledUndoSave):
                case nameof(Load):
                case nameof(IsEnabledLoad):
                case nameof(Search):
                case nameof(ClearBookingData):
                case nameof(IsEnabledClearBookingData):
                    return new[] { "CurrentFacility", "SelectedFacilityCharge" };

                // FacilityMaterial assignment
                case nameof(AddFacilityMaterial):
                case nameof(IsEnabledAddFacilityMaterial):
                    return new[] { "CurrentFacility", "SelectedMaterial" };
                case nameof(DeleteFacilityMaterial):
                case nameof(IsEnabledDeleteFacilityMaterial):
                    return new[] { "CurrentFacility", "SelectedFacilityMaterial" };

                // Booking operations
                case nameof(InwardFacilityMovement):
                case nameof(IsEnabledInwardFacilityMovement):
                    return new[] { "CurrentBookParamInwardMovement" };
                case nameof(InwardFacilityLotGenerateDlg):
                    return new[] { "CurrentBookParamInwardMovement" };
                case nameof(OutwardFacilityMovement):
                case nameof(IsEnabledOutwardFacilityMovement):
                    return new[] { "CurrentBookParamOutwardMovement" };
                case nameof(FacilityRelocation):
                case nameof(IsEnabledFacilityRelocation):
                    return new[] { "CurrentBookParamRelocation" };
                case nameof(LockFacility):
                case nameof(IsEnabledLockFacility):
                case nameof(LockFacilityAbsolute):
                case nameof(IsEnabledLockFacilityAbsolute):
                case nameof(ReleaseFacility):
                case nameof(IsEnabledReleaseFacility):
                case nameof(ReleaseFacilityAbsolute):
                case nameof(IsEnabledReleaseFacilityAbsolute):
                    return new[] { "CurrentFacility", "CurrentBookParamReleaseAndLock" };
                case nameof(NotAvailableFacility):
                case nameof(IsEnabledNotAvailableFacility):
                case nameof(AvailableFacility):
                case nameof(IsEnabledAvailableFacility):
                    return new[] { "CurrentFacility", "CurrentBookParamNotAvailable" };
                case nameof(StartFacilityAdjust):
                case nameof(IsEnabledStartFacilityAdjust):
                    return new[] { "CurrentFacility", "CurrentBookParamMatching" };
                case nameof(FacilityReassign):
                case nameof(IsEnabledFacilityReassign):
                    return new[] { "CurrentBookParamReassignMat" };
                
                // Navigation methods
                case nameof(NavigateToFacilityLot):
                case nameof(IsEnabledNavigateToFacilityLot):
                case nameof(NavigateToFacilityLotOverview):
                case nameof(IsEnabledNavigateToFacilityLotOverview):
                case nameof(NavigateToFacilityCharge):
                case nameof(IsEnabledNavigateToFacilityCharge):
                case nameof(NavigateToMaterialOverview):
                case nameof(IsEnabledNavigateToMaterialOverview):
                    return new[] { "SelectedFacilityCharge" };
                case nameof(NavigateToFacilityOverview):
                case nameof(IsEnabledNavigateToFacilityOverview):
                    return new[] { "SelectedFacility" };
                case nameof(NavigateToOrder):
                case nameof(IsEnabledNavigateToOrder):
                    return new[] { "SelectedFacilityCharge" };
                
                // Dialog methods
                case nameof(ShowDialogFacility):
                    return new[] { "CurrentFacility" };
                case nameof(ShowDialogOrderInfo):
                    return new[] { "SelectedFacilityCharge" };
                case nameof(DialogOK):
                case nameof(DialogCancel):
                    return Array.Empty<string>();
                case nameof(OnActivate):
                    return new[] { "CurrentFacility" };
                
                default:
                    return base.GetPropsToObserveForIsEnabled(acMethodName);
            }
        }

        #endregion

    }

}
