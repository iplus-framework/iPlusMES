// Copyright (c) 2024, gipSoft d.o.o.
// Licensed under the GNU GPLv3 License. See LICENSE file in the project root for full license information.
// ***********************************************************************
// Assembly         : gip.bso.logistics
// Author           : DLisak
// Created          : 10-16-2012
//
// Last Modified By : APinter
// Last Modified On : 26.12.2018
// ***********************************************************************
// <copyright file="BSOTourplan.cs" company="gip mbh, Oftersheim, Germany">
//     Copyright (c) gip mbh, Oftersheim, Germany. All rights reserved.
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using gip.mes.datamodel;
using gip.core.datamodel;
using gip.core.autocomponent;
using gip.mes.autocomponent;
using gip.bso.sales;
using gip.bso.purchasing;
using gip.mes.facility;
using Microsoft.EntityFrameworkCore;

namespace gip.bso.logistics
{
    /// <summary>
    /// Businessobject or App for vehicle route planning (tour planning).
    /// To search for records, enter the search string in the SearchWord property.
    /// The database result is copied to the TourplanList property.
    /// Then call the NavigateFirst() method to set CurrentTourplan with the first record in the list.
    /// CurrentTourplan is used to display and edit the currently selected tour.
    /// Property changes should always be made to CurrentTourplan and when all field values have been changed, the Save() method should be called to save the changes in the database before navigating to the next record or creating a new record.
    /// The New() method creates a new tour (Tourplan) with a new tour number and assigns it to the CurrentTourplan property.
    /// The Delete() method deletes the current tour provided there are no foreign key relationships from other tables.
    /// Always call the Save() method after calling Delete() to execute the delete operation in the database.
    /// The Load() method updates the CurrentTourplan object with fresh database data if another user has made changes in the background.
    /// A tour consists of tour positions (TourplanPos) which are created automatically when order positions are assigned to the tour.
    /// To assign an open purchase order position, select it in the InOrderPosList property and call the AssignInOrderPos() method.
    /// The position is moved to the InOrderTourPosList property, a delivery note (DeliveryNote) with a delivery note position is created for the delivery address of the order and the delivery note is linked to a tour position of the delivery address.
    /// To remove an assigned position from the tour, select it in the InOrderTourPosList property and call the UnassignInOrderPos() method. Delivery notes that become empty by this are deleted.
    /// The same applies to sales order positions with the OutOrderPosList and OutOrderTourPosList properties and the AssignOutOrderPos() and UnassignOutOrderPos() methods.
    /// The FilterDialogInOrderPos() and FilterDialogOutOrderPos() methods open a query dialog to filter the open order positions.
    /// Assignments that are not saved yet are kept in memory until the Save() method is called; the UndoSave() method discards them.
    /// Visit the https://github.com/search?q=org%3Aiplus-framework%20BSOTourplan&amp;type=code on github to read the source code and get a full understanding, or use the github MCP API and search for the class name.
    /// </summary>
    [ACClassInfo(Const.PackName_VarioLogistics, "en{'Vehicle Route'}de{'Tour'}", Global.ACKinds.TACBSO, Global.ACStorableTypes.NotStorable, true, true, Const.QueryPrefix + Tourplan.ClassName,
        Description = @"Businessobject or App for vehicle route planning (tour planning).
        To search for records, enter the search string in the SearchWord property.
        The database result is copied to the TourplanList property.
        Then call the NavigateFirst() method to set CurrentTourplan with the first record in the list.
        CurrentTourplan is used to display and edit the currently selected tour.
        Property changes should always be made to CurrentTourplan and when all field values have been changed, the Save() method should be called to save the changes in the database before navigating to the next record or creating a new record.
        The New() method creates a new tour (Tourplan) with a new tour number and assigns it to the CurrentTourplan property.
        The Delete() method deletes the current tour provided there are no foreign key relationships from other tables.
        Always call the Save() method after calling Delete() to execute the delete operation in the database.
        The Load() method updates the CurrentTourplan object with fresh database data if another user has made changes in the background.
        A tour consists of tour positions (TourplanPos) which are created automatically when order positions are assigned to the tour.
        To assign an open purchase order position, select it in the InOrderPosList property and call the AssignInOrderPos() method.
        The position is moved to the InOrderTourPosList property, a delivery note (DeliveryNote) with a delivery note position is created for the delivery address of the order and the delivery note is linked to a tour position of the delivery address.
        To remove an assigned position from the tour, select it in the InOrderTourPosList property and call the UnassignInOrderPos() method. Delivery notes that become empty by this are deleted.
        The same applies to sales order positions with the OutOrderPosList and OutOrderTourPosList properties and the AssignOutOrderPos() and UnassignOutOrderPos() methods.
        The FilterDialogInOrderPos() and FilterDialogOutOrderPos() methods open a query dialog to filter the open order positions.
        Assignments that are not saved yet are kept in memory until the Save() method is called; the UndoSave() method discards them.
        Visit the https://github.com/search?q=org%3Aiplus-framework%20BSOTourplan&type=code on github to read the source code and get a full understanding, or use the github MCP API and search for the class name.
        ")]
    [ACQueryInfo(Const.PackName_VarioLogistics, Const.QueryPrefix + "OutOrderPosOpen", "en{'Open Sales Order Item'}de{'Offene Auftragsposition'}", typeof(OutOrderPos), OutOrderPos.ClassName, "MDDelivPosState\\MDDelivPosStateIndex", "TargetDeliveryDate,Material\\MaterialNo")]
    [ACQueryInfo(Const.PackName_VarioLogistics, Const.QueryPrefix + "InOrderPosOpen", "en{'Open Purchase Order Item'}de{'Offene Bestellposition'}", typeof(InOrderPos), InOrderPos.ClassName, "MDDelivPosState\\MDDelivPosStateIndex", "TargetDeliveryDate,Material\\MaterialNo")]
    public class BSOTourplan : ACBSOvbNav
    {
        #region c´tors
        /// <summary>
        /// Initializes a new instance of the <see cref="BSOTourplan"/> class.
        /// </summary>
        /// <param name="acType">Type of the ac.</param>
        /// <param name="content">The content.</param>
        /// <param name="parentACObject">The parent AC object.</param>
        /// <param name="parameter">The parameter.</param>
        /// <param name="acIdentifier">The ac identifier.</param>
        public BSOTourplan(gip.core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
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

            _OutDeliveryNoteManager = ACOutDeliveryNoteManager.ACRefToServiceInstance(this);
            if (_OutDeliveryNoteManager == null)
                throw new Exception("OutDeliveryNoteManager not configured");

            _InDeliveryNoteManager = ACInDeliveryNoteManager.ACRefToServiceInstance(this);
            if (_InDeliveryNoteManager == null)
                throw new Exception("InDeliveryNoteManager not configured");

            _ACFacilityManager = FacilityManager.ACRefToServiceInstance(this);
            if (_ACFacilityManager == null)
                throw new Exception("FacilityManager not configured");

            Search();
            return true;
        }

        public override async Task<bool> ACDeInit(bool deleteACClassTask = false)
        {
            ACOutDeliveryNoteManager.DetachACRefFromServiceInstance(this, _OutDeliveryNoteManager);
            _OutDeliveryNoteManager = null;
            ACInDeliveryNoteManager.DetachACRefFromServiceInstance(this, _InDeliveryNoteManager);
            _InDeliveryNoteManager = null;
            FacilityManager.DetachACRefFromServiceInstance(this, _ACFacilityManager);
            _ACFacilityManager = null;

            this._AccessInOrderPos = null;
            this._AccessOutOrderPos = null;
            this._CurrentInOrderTourPos = null;
            this._CurrentOutOrderTourPos = null;
            this._SelectedInOrderTourPos = null;
            this._SelectedOutOrderTourPos = null;
            this._AddedUnsavedDeliveryNotes = null;
            //this._BingMaps = null;
            this._StateCompletelyAssigned = null;
            this._UnSavedAssignedPickingInOrderPos = null;
            this._UnSavedAssignedPickingOutOrderPos = null;
            this._UnSavedUnAssignedInOrderPos = null;
            this._UnSavedUnAssignedOutOrderPos = null;
            var b = await base.ACDeInit(deleteACClassTask);
            if (_AccessInOrderPos != null)
            {
                await _AccessInOrderPos.ACDeInit(false);
                _AccessInOrderPos = null;
            }
            if (_AccessOutOrderPos != null)
            {
                await _AccessOutOrderPos.ACDeInit(false);
                _AccessOutOrderPos = null;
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

        #region local
        protected ACRef<ACOutDeliveryNoteManager> _OutDeliveryNoteManager = null;
        protected ACOutDeliveryNoteManager OutDeliveryNoteManager
        {
            get
            {
                if (_OutDeliveryNoteManager == null)
                    return null;
                return _OutDeliveryNoteManager.ValueT;
            }
        }

        protected ACRef<ACInDeliveryNoteManager> _InDeliveryNoteManager = null;
        protected ACInDeliveryNoteManager InDeliveryNoteManager
        {
            get
            {
                if (_InDeliveryNoteManager == null)
                    return null;
                return _InDeliveryNoteManager.ValueT;
            }
        }

        protected ACRef<ACComponent> _ACFacilityManager = null;
        protected ACComponent ACFacilityManager
        {
            get
            {
                if (_ACFacilityManager == null)
                    return null;
                return _ACFacilityManager.ValueT;
            }
        }
        #endregion

        #region Tourplan
        public override IAccessNav AccessNav { get { return AccessPrimary; } }
        /// <summary>
        /// The _ access primary
        /// </summary>
        ACAccessNav<Tourplan> _AccessPrimary;
        /// <summary>
        /// Gets the access primary.
        /// </summary>
        /// <value>The access primary.</value>
        [ACPropertyAccessPrimary(690, Tourplan.ClassName, Description = "Navigation access to the Tourplan entities. Used to search, list and navigate between tours.")]
        public ACAccessNav<Tourplan> AccessPrimary
        {
            get
            {
                if (_AccessPrimary == null && ACType != null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQueryByClass(null, PrimaryNavigationquery(), ACType.ACIdentifier);
                    if (navACQueryDefinition != null)
                    {
                        ACSortItem sortItem = navACQueryDefinition.ACSortColumns.Where(c => c.ACIdentifier == "TourplanNo").FirstOrDefault();
                        if (sortItem != null && sortItem.IsConfiguration)
                        {
                            sortItem.SortDirection = Global.SortDirections.descending;
                        }
                    }

                    _AccessPrimary = navACQueryDefinition.NewAccessNav<Tourplan>(Tourplan.ClassName, this);
                }
                return _AccessPrimary;
            }
        }

        /// <summary>
        /// Gets or sets the current tourplan.
        /// </summary>
        /// <value>The current tourplan.</value>
        [ACPropertyCurrent(601, Tourplan.ClassName, Description = "Gets or sets the current tour (Tourplan). Used to display and edit the currently selected tour. Changing the value refreshes the open and assigned order position lists.")]
        public Tourplan CurrentTourplan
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
                OnPropertyChanged("CurrentTourplan");
                RefreshOutOrderPosList();
                OnPropertyChanged("OutOrderTourPosList");
                RefreshInOrderPosList();
                OnPropertyChanged("InOrderTourPosList");
            }
        }

        /// <summary>
        /// Gets the tourplan list.
        /// </summary>
        /// <value>The tourplan list.</value>
        [ACPropertyList(602, Tourplan.ClassName, Description = "Gets the list of tours (Tourplan) resulting from the last search.")]
        public IEnumerable<Tourplan> TourplanList
        {
            get
            {
                if (AccessPrimary == null)
                    return null;
                return AccessPrimary.NavList;
            }
        }

        /// <summary>
        /// Gets or sets the selected tourplan.
        /// </summary>
        /// <value>The selected tourplan.</value>
        [ACPropertySelected(603, Tourplan.ClassName, Description = "Gets or sets the tour (Tourplan) currently selected in the tour list.")]
        public Tourplan SelectedTourplan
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
                OnPropertyChanged("SelectedTourplan");
            }
        }
        #endregion

        #region InOrderTour
        /// <summary>
        /// The _ current in order tour pos
        /// </summary>
        InOrderPos _CurrentInOrderTourPos;
        /// <summary>
        /// Gets or sets the current in order tour pos.
        /// </summary>
        /// <value>The current in order tour pos.</value>
        [ACPropertyCurrent(604, "InOrderTourPos", Description = "Gets or sets the current purchase order position (InOrderPos) that is assigned to the current tour.")]
        public InOrderPos CurrentInOrderTourPos
        {
            get
            {
                return _CurrentInOrderTourPos;
            }
            set
            {
                _CurrentInOrderTourPos = value;
                OnPropertyChanged("CurrentInOrderTourPos");
            }
        }

        /// <summary>
        /// The _ added unsaved delivery notes
        /// </summary>
        private List<DeliveryNote> _AddedUnsavedDeliveryNotes = new List<DeliveryNote>();
        /// <summary>
        /// Gets the in order tour pos list.
        /// </summary>
        /// <value>The in order tour pos list.</value>
        [ACPropertyList(605, "InOrderTourPos", Description = "Gets the purchase order positions (InOrderPos) that are currently assigned to the current tour via delivery note positions.")]
        public IEnumerable<InOrderPos> InOrderTourPosList
        {
            get
            {
                if (CurrentTourplan == null || AssignedInDeliveryNotePosList == null)
                    return null;
                return AssignedInDeliveryNotePosList.Select(c => c.InOrderPos);
            }
        }

        /// <summary>
        /// The _ selected in order tour pos
        /// </summary>
        InOrderPos _SelectedInOrderTourPos;
        /// <summary>
        /// Gets or sets the selected in order tour pos.
        /// </summary>
        /// <value>The selected in order tour pos.</value>
        [ACPropertySelected(606, "InOrderTourPos", Description = "Gets or sets the assigned purchase order position (InOrderPos) currently selected in the tour positions list. Used by UnassignInOrderPos().")]
        public InOrderPos SelectedInOrderTourPos
        {
            get
            {
                return _SelectedInOrderTourPos;
            }
            set
            {
                _SelectedInOrderTourPos = value;
                OnPropertyChanged("SelectedInOrderTourPos");
            }
        }

        public IEnumerable<DeliveryNotePos> AssignedInDeliveryNotePosList
        {
            get
            {
                if (CurrentTourplan == null)
                    return null;
                if (CurrentTourplan == null)
                    return null;
                List<DeliveryNotePos> tourPosList = new List<DeliveryNotePos>();
                foreach (DeliveryNote deliveryNote in AssignedDeliveryNotes)
                {
                    foreach (DeliveryNotePos deliveryNotePos in deliveryNote.DeliveryNotePos_DeliveryNote)
                    {
                        if (deliveryNotePos.InOrderPos != null)
                            tourPosList.Add(deliveryNotePos);
                    }
                }
                return tourPosList;
            }
        }
        #endregion

        #region OutOrderTour
        /// <summary>
        /// The _ current out order tour pos
        /// </summary>
        OutOrderPos _CurrentOutOrderTourPos;
        /// <summary>
        /// Gets or sets the current out order tour pos.
        /// </summary>
        /// <value>The current out order tour pos.</value>
        [ACPropertyCurrent(607, "OutOrderTourPos", Description = "Gets or sets the current sales order position (OutOrderPos) that is assigned to the current tour.")]
        public OutOrderPos CurrentOutOrderTourPos
        {
            get
            {
                return _CurrentOutOrderTourPos;
            }
            set
            {
                _CurrentOutOrderTourPos = value;
                OnPropertyChanged("CurrentOutOrderTourPos");
            }
        }

        /// <summary>
        /// Gets the out order tour pos list.
        /// </summary>
        /// <value>The out order tour pos list.</value>
        [ACPropertyList(608, "OutOrderTourPos", Description = "Gets the sales order positions (OutOrderPos) that are currently assigned to the current tour via delivery note positions.")]
        public IEnumerable<OutOrderPos> OutOrderTourPosList
        {
            get
            {
                if (CurrentTourplan == null || AssignedOutDeliveryNotePosList == null)
                    return null;
                return AssignedOutDeliveryNotePosList.Select(c => c.OutOrderPos);
            }
        }

        /// <summary>
        /// The _ selected out order tour pos
        /// </summary>
        OutOrderPos _SelectedOutOrderTourPos;
        /// <summary>
        /// Gets or sets the selected out order tour pos.
        /// </summary>
        /// <value>The selected out order tour pos.</value>
        [ACPropertySelected(609, "OutOrderTourPos", Description = "Gets or sets the assigned sales order position (OutOrderPos) currently selected in the tour positions list. Used by UnassignOutOrderPos().")]
        public OutOrderPos SelectedOutOrderTourPos
        {
            get
            {
                return _SelectedOutOrderTourPos;
            }
            set
            {
                _SelectedOutOrderTourPos = value;
                OnPropertyChanged("SelectedOutOrderTourPos");
            }
        }

        public IEnumerable<DeliveryNotePos> AssignedOutDeliveryNotePosList
        {
            get
            {
                if (CurrentTourplan == null)
                    return null;
                if (CurrentTourplan == null)
                    return null;
                List<DeliveryNotePos> tourPosList = new List<DeliveryNotePos>();
                foreach (DeliveryNote deliveryNote in AssignedDeliveryNotes)
                {
                    foreach (DeliveryNotePos deliveryNotePos in deliveryNote.DeliveryNotePos_DeliveryNote)
                    {
                        if (deliveryNotePos.OutOrderPos != null)
                            tourPosList.Add(deliveryNotePos);
                    }
                }
                return tourPosList;
            }
        }

        #endregion


        #region InOrder
        private List<InOrderPos> _UnSavedUnAssignedInOrderPos = new List<InOrderPos>();
        private List<InOrderPos> _UnSavedAssignedPickingInOrderPos = new List<InOrderPos>();


        /// <summary>
        /// The _ access delivery note pos
        /// </summary>
        ACAccessNav<InOrderPos> _AccessInOrderPos;
        /// <summary>
        /// Gets the access delivery note pos.
        /// </summary>
        /// <value>The access delivery note pos.</value>
        [ACPropertyAccess(691, InOrderPos.ClassName, Description = "Query access to open purchase order positions (InOrderPos) that are not yet completely assigned to a delivery note and can be planned on a tour.")]
        public ACAccessNav<InOrderPos> AccessInOrderPos
        {
            get
            {
                if (_AccessInOrderPos == null && ACType != null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQuery(null, Const.QueryPrefix + "InOrderPosOpen", ACType.ACIdentifier);
                    bool rebuildACQueryDef = false;
                    short assigned = (short)MDDelivPosState.DelivPosStates.CompletelyAssigned;
                    if (!navACQueryDefinition.ACFilterColumns.Any())
                    {
                        rebuildACQueryDef = true;
                    }
                    else
                    {
                        int countFoundCorrect = 0;
                        foreach (ACFilterItem filterItem in navACQueryDefinition.ACFilterColumns)
                        {
                            if (filterItem.PropertyName == "MDDelivPosState\\MDDelivPosStateIndex")
                            {
                                if (filterItem.SearchWord == assigned.ToString() && filterItem.LogicalOperator == Global.LogicalOperators.lessThan)
                                    countFoundCorrect++;
                            }
                            else if (filterItem.PropertyName == "InOrderPos1_ParentInOrderPos")
                            {
                                if (String.IsNullOrEmpty(filterItem.SearchWord) && filterItem.LogicalOperator == Global.LogicalOperators.isNull)
                                    countFoundCorrect++;
                            }
                        }
                        if (countFoundCorrect < 2)
                            rebuildACQueryDef = true;
                    }
                    if (rebuildACQueryDef)
                    {
                        navACQueryDefinition.ClearFilter(true);
                        navACQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.filter, "MDDelivPosState\\MDDelivPosStateIndex", Global.LogicalOperators.lessThan, Global.Operators.and, assigned.ToString(), true));
                        navACQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.filter, "InOrderPos1_ParentInOrderPos", Global.LogicalOperators.isNull, Global.Operators.and, "", true));
                        navACQueryDefinition.SaveConfig(true);
                    }
                    _AccessInOrderPos = navACQueryDefinition.NewAccessNav<InOrderPos>(InOrderPos.ClassName, this);
                    _AccessInOrderPos.AutoSaveOnNavigation = false;
                }
                return _AccessInOrderPos;
            }
        }

        /// <summary>
        /// Gets or sets the current in order pos.
        /// </summary>
        /// <value>The current in order pos.</value>
        [ACPropertyCurrent(610, InOrderPos.ClassName, Description = "Gets or sets the current open purchase order position (InOrderPos) that can be assigned to the tour.")]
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
                if (AccessInOrderPos == null)
                    return;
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
        [ACPropertyList(611, InOrderPos.ClassName, Description = "Gets the list of open purchase order positions (InOrderPos) that are not yet assigned to the current tour. Unsaved assignments made in this session are considered.")]
        public IEnumerable<InOrderPos> InOrderPosList
        {
            get
            {
                if (AccessInOrderPos == null)
                    return null;
                if (CurrentTourplan != null)
                {
                    List<InOrderPos> addedPositions = new List<InOrderPos>();
                    foreach (TourplanPos tourPos in CurrentTourplan.TourplanPos_Tourplan.Where(c => c.EntityState == EntityState.Added))
                    {
                        foreach (DeliveryNote addedDeliveryNote in tourPos.DeliveryNote_TourplanPos)
                        {
                            addedPositions.AddRange(addedDeliveryNote.DeliveryNotePos_DeliveryNote.Where(c => c.EntityState == EntityState.Added
                                && c.InOrderPos != null
                                && c.InOrderPos.InOrderPos1_ParentInOrderPos != null
                                && c.InOrderPos.InOrderPos1_ParentInOrderPos.MDDelivPosState == StateCompletelyAssigned
                                ).Select(c => c.InOrderPos.InOrderPos1_ParentInOrderPos));
                        }
                    }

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
        [ACPropertySelected(612, InOrderPos.ClassName, Description = "Gets or sets the open purchase order position (InOrderPos) currently selected in the open positions list. Used by AssignInOrderPos().")]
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
                if (AccessInOrderPos == null)
                    return;
                AccessInOrderPos.Selected = value;
                OnPropertyChanged("SelectedInOrderPos");
                CurrentInOrderPos = value;
            }
        }

        #endregion

        #region OutOrder
        private List<OutOrderPos> _UnSavedUnAssignedOutOrderPos = new List<OutOrderPos>();
        private List<OutOrderPos> _UnSavedAssignedPickingOutOrderPos = new List<OutOrderPos>();

        /// <summary>
        /// The _ access delivery note pos
        /// </summary>
        ACAccessNav<OutOrderPos> _AccessOutOrderPos;
        /// <summary>
        /// Gets the access delivery note pos.
        /// </summary>
        /// <value>The access delivery note pos.</value>
        [ACPropertyAccess(692, OutOrderPos.ClassName, Description = "Query access to open sales order positions (OutOrderPos) that are not yet completely assigned to a delivery note and can be planned on a tour.")]
        public ACAccessNav<OutOrderPos> AccessOutOrderPos
        {
            get
            {
                if (_AccessOutOrderPos == null && ACType != null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQuery(null, Const.QueryPrefix + "OutOrderPosOpen", ACType.ACIdentifier);
                    bool rebuildACQueryDef = false;
                    short assigned = (short)MDDelivPosState.DelivPosStates.CompletelyAssigned;
                    if (!navACQueryDefinition.ACFilterColumns.Any())
                    {
                        rebuildACQueryDef = true;
                    }
                    else
                    {
                        int countFoundCorrect = 0;
                        foreach (ACFilterItem filterItem in navACQueryDefinition.ACFilterColumns)
                        {
                            if (filterItem.PropertyName == "MDDelivPosState\\MDDelivPosStateIndex")
                            {
                                if (filterItem.SearchWord == assigned.ToString() && filterItem.LogicalOperator == Global.LogicalOperators.lessThan)
                                    countFoundCorrect++;
                            }
                            else if (filterItem.PropertyName == "OutOrderPos1_ParentOutOrderPos")
                            {
                                if (String.IsNullOrEmpty(filterItem.SearchWord) && filterItem.LogicalOperator == Global.LogicalOperators.isNull)
                                    countFoundCorrect++;
                            }
                        }
                        if (countFoundCorrect < 2)
                            rebuildACQueryDef = true;
                    }
                    if (rebuildACQueryDef)
                    {
                        navACQueryDefinition.ClearFilter(true);
                        navACQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.filter, "MDDelivPosState\\MDDelivPosStateIndex", Global.LogicalOperators.lessThan, Global.Operators.and, assigned.ToString(), true));
                        navACQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.filter, "OutOrderPos1_ParentOutOrderPos", Global.LogicalOperators.isNull, Global.Operators.and, "", true));
                        navACQueryDefinition.SaveConfig(true);
                    }
                    _AccessOutOrderPos = navACQueryDefinition.NewAccessNav<OutOrderPos>(OutOrderPos.ClassName, this);
                    _AccessOutOrderPos.AutoSaveOnNavigation = false;
                }
                return _AccessOutOrderPos;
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
            if (acAccess == _AccessInOrderPos)
            {
                _AccessInOrderPos.NavSearch(this.DatabaseApp);
                OnPropertyChanged("InOrderPosList");
                return true;
            }
            else if (acAccess == _AccessOutOrderPos)
            {
                _AccessOutOrderPos.NavSearch(this.DatabaseApp);
                OnPropertyChanged("OutOrderPosList");
                return true;
            }
            return base.ExecuteNavSearch(acAccess);
        }


        /// <summary>
        /// Gets or sets the current in order pos.
        /// </summary>
        /// <value>The current in order pos.</value>
        [ACPropertyCurrent(613, OutOrderPos.ClassName, Description = "Gets or sets the current open sales order position (OutOrderPos) that can be assigned to the tour.")]
        public OutOrderPos CurrentOutOrderPos
        {
            get
            {
                if (AccessOutOrderPos == null)
                    return null;
                return AccessOutOrderPos.Current;
            }
            set
            {
                if (AccessOutOrderPos == null)
                    return;
                AccessOutOrderPos.Current = value;
                OnPropertyChanged("CurrentOutOrderPos");
            }
        }


        /// <summary>
        /// Gets the in order pos list.
        /// </summary>
        /// <value>The in order pos list.</value>
        [ACPropertyList(614, OutOrderPos.ClassName, Description = "Gets the list of open sales order positions (OutOrderPos) that are not yet assigned to the current tour. Unsaved assignments made in this session are considered.")]
        public IEnumerable<OutOrderPos> OutOrderPosList
        {
            get
            {
                if (AccessOutOrderPos == null)
                    return null;
                if (CurrentTourplan != null)
                {
                    List<OutOrderPos> addedPositions = new List<OutOrderPos>();
                    foreach (TourplanPos tourPos in CurrentTourplan.TourplanPos_Tourplan.Where(c => c.EntityState == EntityState.Added))
                    {
                        foreach (DeliveryNote addedDeliveryNote in tourPos.DeliveryNote_TourplanPos)
                        {
                            addedPositions.AddRange(addedDeliveryNote.DeliveryNotePos_DeliveryNote.Where(c => c.EntityState == EntityState.Added
                                && c.OutOrderPos != null
                                && c.OutOrderPos.OutOrderPos1_ParentOutOrderPos != null
                                && c.OutOrderPos.OutOrderPos1_ParentOutOrderPos.MDDelivPosState == StateCompletelyAssigned
                                ).Select(c => c.OutOrderPos.OutOrderPos1_ParentOutOrderPos));
                        }
                    }

                    if (addedPositions.Any())
                    {
                        if (_UnSavedUnAssignedOutOrderPos.Any())
                            return AccessOutOrderPos.NavList.Except(addedPositions).Union(_UnSavedUnAssignedOutOrderPos);
                        else
                            return AccessOutOrderPos.NavList.Except(addedPositions);
                    }
                    else if (_UnSavedUnAssignedOutOrderPos.Any())
                    {
                        return AccessOutOrderPos.NavList.Union(_UnSavedUnAssignedOutOrderPos);
                    }
                }
                return AccessOutOrderPos.NavList;
            }
        }

        /// <summary>
        /// Gets or sets the selected in order pos.
        /// </summary>
        /// <value>The selected in order pos.</value>
        [ACPropertySelected(615, OutOrderPos.ClassName, Description = "Gets or sets the open sales order position (OutOrderPos) currently selected in the open positions list. Used by AssignOutOrderPos().")]
        public OutOrderPos SelectedOutOrderPos
        {
            get
            {
                if (AccessOutOrderPos == null)
                    return null;
                return AccessOutOrderPos.Selected;
            }
            set
            {
                if (AccessOutOrderPos == null)
                    return;
                AccessOutOrderPos.Selected = value;
                OnPropertyChanged("SelectedOutOrderPos");
                CurrentOutOrderPos = value;
            }
        }
        #endregion

        #region Unassigned DeliveryNotes
        // TODO: Lieferscheine die in BSOOutDelivNote oder BSOInDeliveryNote angelegt worden sind,
        // Nun aber eine Tour zugeorndet werden sollen
        #endregion

        #region Assigned DeliveryNotes
        public List<DeliveryNote> AssignedDeliveryNotes
        {
            get
            {
                if (CurrentTourplan == null)
                    return new List<DeliveryNote>();
                List<DeliveryNote> deliveryNotes = _AddedUnsavedDeliveryNotes.ToList();
                var queryDeliveryNotes = DatabaseApp.DeliveryNote.Where(c => c.TourplanPos.TourplanID == CurrentTourplan.TourplanID);
                if (queryDeliveryNotes.Any())
                    deliveryNotes.AddRange(queryDeliveryNotes);
                return deliveryNotes;
            }
        }
        #endregion

        #region Map
        /*
        /// <summary>
        /// The _ bing maps
        /// </summary>
        BSOTourBingMaps _BingMaps;
        /// <summary>
        /// Gets the bing maps.
        /// </summary>
        /// <value>The bing maps.</value>
        [ACPropertyInfo(616)]
        public BSOTourBingMaps BingMaps
        {
            get
            {
                if (_BingMaps == null)
                {
                    _BingMaps = StartComponent("BSOBingMaps", null, null) as BSOTourBingMaps;
                }
                return _BingMaps;
            }
        }
        */
        #endregion

        #endregion

        #region BSO->ACMethod
        /// <summary>
        /// Saves this instance.
        /// </summary>
        [ACMethodCommand(Tourplan.ClassName, "en{'Save'}de{'Speichern'}", (short)MISort.Save, false, Global.ACKinds.MSMethodPrePost, Description = "Saves all changes of the current tour and its assignments to the database and clears the in-memory lists of unsaved assignments.")]
        public void Save()
        {
            OnSave();
        }

        protected override void OnPostSave()
        {
            _AddedUnsavedDeliveryNotes = new List<DeliveryNote>();
            _UnSavedUnAssignedInOrderPos = new List<InOrderPos>();
            _UnSavedAssignedPickingInOrderPos = new List<InOrderPos>();
            _UnSavedUnAssignedOutOrderPos = new List<OutOrderPos>();
            _UnSavedAssignedPickingOutOrderPos = new List<OutOrderPos>();
            RefreshInOrderPosList(true);
            RefreshOutOrderPosList(true);
            base.OnPostSave();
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
        [ACMethodCommand(Tourplan.ClassName, "en{'Undo'}de{'Nicht speichern'}", (short)MISort.UndoSave, false, Global.ACKinds.MSMethodPrePost, Description = "Discards all unsaved changes of the current tour, including assignments and delivery notes that were created but not saved yet.")]
        public void UndoSave()
        {
            OnUndoSave();
        }

        protected override void OnPostUndoSave()
        {
            _AddedUnsavedDeliveryNotes = new List<DeliveryNote>();
            _UnSavedUnAssignedInOrderPos = new List<InOrderPos>();
            _UnSavedAssignedPickingInOrderPos = new List<InOrderPos>();
            _UnSavedUnAssignedOutOrderPos = new List<OutOrderPos>();
            _UnSavedAssignedPickingOutOrderPos = new List<OutOrderPos>();
            RefreshInOrderPosList(true);
            RefreshOutOrderPosList(true);
            base.OnPostUndoSave();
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
        [ACMethodInteraction(Tourplan.ClassName, "en{'Load'}de{'Laden'}", (short)MISort.Load, false, "SelectedTourplan", Global.ACKinds.MSMethodPrePost, Description = "Reloads the selected tour with fresh database data, including its tour positions, if another user has made changes in the background.")]
        public void Load(bool requery = false)
        {
            if (!PreExecute("Load"))
                return;
            LoadEntity<Tourplan>(requery, () => SelectedTourplan, () => CurrentTourplan, c => CurrentTourplan = c,
                        DatabaseApp.Tourplan
                        .Include(c => c.TourplanPos_Tourplan)
                        .Where(c => c.TourplanID == SelectedTourplan.TourplanID));
            PostExecute("Load");
        }

        /// <summary>
        /// Determines whether [is enabled load].
        /// </summary>
        /// <returns><c>true</c> if [is enabled load]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledLoad()
        {
            return SelectedTourplan != null;
        }

        /// <summary>
        /// News this instance.
        /// </summary>
        [ACMethodInteraction(Tourplan.ClassName, Const.New, (short)MISort.New, true, "SelectedTourplan", Global.ACKinds.MSMethodPrePost, Description = "Creates a new tour (Tourplan) with a new tour number and assigns it to the CurrentTourplan property. Fill in the required fields and call Save().")]
        public void New()
        {
            if (!PreExecute("New")) return;
            string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(Tourplan), Tourplan.NoColumnName, Tourplan.FormatNewNo, this);
            CurrentTourplan = Tourplan.NewACObject(DatabaseApp, null, secondaryKey);
            //Database.Tourplan.AddObject(CurrentTourplan);
            DatabaseApp.Tourplan.Add(CurrentTourplan);
            ACState = Const.SMNew;
            PostExecute("New");

        }

        /// <summary>
        /// Determines whether [is enabled new].
        /// </summary>
        /// <returns><c>true</c> if [is enabled new]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledNew()
        {
            return true;
        }

        /// <summary>
        /// Deletes this instance.
        /// </summary>
        [ACMethodInteraction(Tourplan.ClassName, Const.Delete, (short)MISort.Delete, true, "CurrentTourplan", Global.ACKinds.MSMethodPrePost, Description = "Deletes the current tour (Tourplan) provided there are no foreign key relationships from other tables. Call Save() afterwards to execute the delete operation in the database.")]
        public void Delete()
        {
            if (!PreExecute("Delete"))
                return;
            if (AccessPrimary == null)
                return;
            Msg msg = CurrentTourplan.DeleteACObject(DatabaseApp, true);
            if (msg != null)
            {
                Messages.MsgAsync(msg);
                return;
            }
            AccessPrimary.NavList.Remove(CurrentTourplan);
            SelectedTourplan = AccessPrimary.NavList.FirstOrDefault();
            Load();
            PostExecute("Delete");
        }

        /// <summary>
        /// Determines whether [is enabled delete].
        /// </summary>
        /// <returns><c>true</c> if [is enabled delete]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledDelete()
        {
            return CurrentTourplan != null;
        }

        /// <summary>
        /// Searches this instance.
        /// </summary>
        [ACMethodCommand(Tourplan.ClassName, "en{'Search'}de{'Suchen'}", (short)MISort.Search, Description = "Searches tours with the current search criteria and copies the result to the TourplanList property; also refreshes the open order position lists.")]
        public void Search()
        {
            if (AccessPrimary == null)
                return;
            AccessPrimary.NavSearch(DatabaseApp);
            OnPropertyChanged("TourplanList");
            RefreshInOrderPosList();
            RefreshOutOrderPosList();
        }
        #endregion

        #region InOrder-Assignment
        /// <summary>
        /// Assigns the in order pos.
        /// </summary>
        [ACMethodInteraction(InOrderPos.ClassName, "en{'>'}de{'>'}", 600, true, "SelectedInOrderPos", Description = "Assigns the selected open purchase order position (SelectedInOrderPos) to the current tour. Creates a delivery note with a delivery note position for the delivery address of the order and a tour position for the delivery address if none exists yet.")]
        public void AssignInOrderPos()
        {
            if (!IsEnabledAssignInOrderPos())
                return;

            try
            {
                DeliveryNote deliveryNote = AssignedDeliveryNotes.Where(c => c.DeliveryCompanyAddressID == SelectedInOrderPos.InOrder.DeliveryCompanyAddressID).FirstOrDefault();
                if (deliveryNote == null)
                {
                    string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(DeliveryNote), DeliveryNote.NoColumnName, DeliveryNote.FormatNewNo, this);
                    deliveryNote = DeliveryNote.NewACObject(DatabaseApp, null, secondaryKey);
                    DatabaseApp.DeliveryNote.Add(deliveryNote);
                    _AddedUnsavedDeliveryNotes.Add(deliveryNote);
                    deliveryNote.DeliveryCompanyAddress = SelectedInOrderPos.InOrder.DeliveryCompanyAddress;
                    deliveryNote.ShipperCompanyAddress = SelectedInOrderPos.InOrder.DeliveryCompanyAddress;
                }

                List<object> resultNewEntities = new List<object>();
                Msg result = InDeliveryNoteManager.AssignInOrderPos(CurrentInOrderPos, deliveryNote, null, DatabaseApp, ACFacilityManager, resultNewEntities);
                if (result != null)
                {
                    Messages.MsgAsync(result);
                    return;
                }

                //DeliveryNotePos newDeliveryNotePos = DeliveryNotePos.NewACObject(DatabaseApp, newDeliveryNote);
                //newDeliveryNotePos.InOrderPos = SelectedInOrderPos;
                //SelectedInOrderPos.MDDelivPosState = DatabaseApp.MDDelivPosState.Where(c => c.MDDelivPosStateIndex == (short)MDDelivPosState.DelivPosStates.CompletelyAssigned).First();
                //newDeliveryNote.DeliveryNotePos_DeliveryNote.Add(newDeliveryNotePos);


                TourplanPos tourplanPos = CurrentTourplan.TourplanPos_Tourplan.ToList().Where(c => c.CompanyAddressID == SelectedInOrderPos.InOrder.DeliveryCompanyAddressID).FirstOrDefault();
                if (tourplanPos == null)
                {
                    tourplanPos = TourplanPos.NewACObject(DatabaseApp, CurrentTourplan);
                    tourplanPos.CompanyAddress = SelectedInOrderPos.InOrder.DeliveryCompanyAddress;
                    tourplanPos.Company = SelectedInOrderPos.InOrder.DistributorCompany;
                    CurrentTourplan.TourplanPos_Tourplan.Add(tourplanPos);
                }
                deliveryNote.TourplanPos = tourplanPos;

                if (_UnSavedUnAssignedInOrderPos.Contains(CurrentInOrderPos))
                    _UnSavedUnAssignedInOrderPos.Remove(CurrentInOrderPos);
            }
            catch (Exception e)
            {
                string msg = e.Message;
                if (e.InnerException != null && e.InnerException.Message != null)
                    msg += " Inner:" + e.InnerException.Message;

                Messages.LogException("BSOTourPlan", "AssignInOrderPos", msg);
                return;
            }

            //SelectedInOrderPos.Tourplan = CurrentTourplan;
            RefreshInOrderPosList();
            OnPropertyChanged("InOrderTourPosList");
        }

        /// <summary>
        /// Determines whether [is enabled assign in order pos].
        /// </summary>
        /// <returns><c>true</c> if [is enabled assign in order pos]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledAssignInOrderPos()
        {
            return CurrentTourplan != null && SelectedInOrderPos != null;
        }

        /// <summary>
        /// Unassigns the in order pos.
        /// </summary>
        [ACMethodInteraction(InOrderPos.ClassName, "en{'<'}de{'<'}", 601, true, "SelectedInOrderTourPos", Description = "Removes the selected purchase order position (SelectedInOrderTourPos) from the current tour by unassigning its delivery note position. Delivery notes that become empty are deleted.")]
        public void UnassignInOrderPos()
        {
            if (!IsEnabledUnassignInOrderPos())
                return;

            DeliveryNotePos deliveryNotePos = AssignedInDeliveryNotePosList.Where(c => c.InOrderPosID == SelectedInOrderTourPos.InOrderPosID).FirstOrDefault();
            if (deliveryNotePos == null)
                return;
            DeliveryNote deliveryNote = deliveryNotePos.DeliveryNote;

            InOrderPos parentInOrderPos = null;
            InOrderPos currentInOrderPos = deliveryNotePos.InOrderPos;
            parentInOrderPos = deliveryNotePos.InOrderPos.InOrderPos1_ParentInOrderPos;

            Msg result = null;
            try
            {
                result = InDeliveryNoteManager.UnassignInOrderPos(deliveryNotePos, DatabaseApp);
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

                Messages.LogException("BSOTourPlan", "UnassignInOrderPos", msg);
                return;
            }

            if (result == null && parentInOrderPos != null)
            {
                if (!_UnSavedUnAssignedInOrderPos.Contains(parentInOrderPos))
                    _UnSavedUnAssignedInOrderPos.Add(parentInOrderPos);

                if (!deliveryNote.DeliveryNotePos_DeliveryNote.Any())
                {
                    deliveryNote.TourplanPos = null;
                    _AddedUnsavedDeliveryNotes.Remove(deliveryNote);
                    if (deliveryNote.EntityState != EntityState.Added)
                        deliveryNote.DeleteACObject(DatabaseApp, true);
                }
            }

            //bool inCache = false;
            //DeliveryNotePos deliveryNotePos = null;
            //DeliveryNote deliveryNote = null;
            //var queryDeliveryNotePos = DatabaseApp.DeliveryNotePos.Where(c => c.InOrderPosID == SelectedInOrderTourPos.InOrderPosID);
            //if (!queryDeliveryNotePos.Any())
            //{
            //    foreach (DeliveryNote deliveryNote2 in _AddedUnsavedDeliveryNotes)
            //    {
            //        foreach (DeliveryNotePos deliveryNotePos2 in deliveryNote2.DeliveryNotePos_DeliveryNote)
            //        {
            //            if ((deliveryNotePos2.InOrderPos != null) && (deliveryNotePos2.InOrderPos == SelectedInOrderTourPos))
            //            {
            //                inCache = true;
            //                deliveryNotePos = deliveryNotePos2;
            //                deliveryNote = deliveryNote2;
            //                break;
            //            }
            //        }
            //    }
            //    if (!inCache)
            //        return;
            //}
            //else
            //{
            //    deliveryNotePos = queryDeliveryNotePos.First();
            //    deliveryNote = deliveryNotePos.DeliveryNote;
            //}


            //deliveryNote.TourplanPos = null;
            //deliveryNotePos.InOrderPos.MDDelivPosState = DatabaseApp.MDDelivPosState.Where(c => c.MDDelivPosStateIndex == (short)MDDelivPosState.DelivPosStates.NotPlanned).First();
            //deliveryNotePos.InOrderPos = null;
            //deliveryNote.DeliveryNotePos_DeliveryNote.Remove(deliveryNotePos);
            //if (!inCache)
            //    deliveryNotePos.DeleteACObject(DatabaseApp, true);
            //_AddedUnsavedDeliveryNotes.Remove(deliveryNote);
            //if (!inCache)
            //    deliveryNote.DeleteACObject(DatabaseApp, true);

            RefreshInOrderPosList();
            OnPropertyChanged("InOrderTourPosList");
        }

        /// <summary>
        /// Determines whether [is enabled unassign in order pos].
        /// </summary>
        /// <returns><c>true</c> if [is enabled unassign in order pos]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledUnassignInOrderPos()
        {
            return CurrentTourplan != null && SelectedInOrderTourPos != null;
        }

        [ACMethodInteraction(DeliveryNote.ClassName, "en{'Filter In-Order'}de{'Filter Bestellungen'}", 602, false, Description = "Opens a query dialog to filter the list of open purchase order positions (InOrderPosList) and refreshes it afterwards.")]
        public async Task<bool> FilterDialogInOrderPos()
        {
            if (AccessInOrderPos == null)
                return false;
            bool result = await AccessInOrderPos.ShowACQueryDialog();
            if (result)
            {
                RefreshInOrderPosList();
            }
            return result;
        }

        #endregion

        #region OutOrder-Assignment
        /// <summary>
        /// Assigns the out order pos.
        /// </summary>
        [ACMethodInteraction(OutOrderPos.ClassName, "en{'>'}de{'>'}", 603, true, "SelectedOutOrderPos", Description = "Assigns the selected open sales order position (SelectedOutOrderPos) to the current tour. Creates a delivery note with a delivery note position for the delivery address of the order and a tour position for the delivery address if none exists yet.")]
        public void AssignOutOrderPos()
        {
            if (!IsEnabledAssignOutOrderPos())
                return;

            try
            {
                DeliveryNote deliveryNote = AssignedDeliveryNotes.Where(c => c.DeliveryCompanyAddressID == SelectedOutOrderPos.OutOrder.DeliveryCompanyAddressID).FirstOrDefault();
                if (deliveryNote == null)
                {
                    string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(DeliveryNote), DeliveryNote.NoColumnName, DeliveryNote.FormatNewNo, this);
                    deliveryNote = DeliveryNote.NewACObject(DatabaseApp, null, secondaryKey);
                    DatabaseApp.DeliveryNote.Add(deliveryNote);
                    _AddedUnsavedDeliveryNotes.Add(deliveryNote);
                    deliveryNote.DeliveryCompanyAddress = SelectedOutOrderPos.OutOrder.DeliveryCompanyAddress;
                    deliveryNote.ShipperCompanyAddress = SelectedOutOrderPos.OutOrder.DeliveryCompanyAddress;
                }

                List<object> resultNewEntities = new List<object>();
                Msg result = OutDeliveryNoteManager.AssignOutOrderPos(CurrentOutOrderPos, deliveryNote, null, DatabaseApp, null, resultNewEntities);
                if (result != null)
                {
                    Messages.MsgAsync(result);
                    return;
                }

                //DeliveryNotePos newDeliveryNotePos = DeliveryNotePos.NewACObject(DatabaseApp, newDeliveryNote);
                //newDeliveryNotePos.OutOrderPos = SelectedOutOrderPos;
                //SelectedOutOrderPos.MDDelivPosState = DatabaseApp.MDDelivPosState.Where(c => c.MDDelivPosStateIndex == (short)MDDelivPosState.DelivPosStates.CompletelyAssigned).First();
                //newDeliveryNote.DeliveryNotePos_DeliveryNote.Add(newDeliveryNotePos);

                TourplanPos tourplanPos = CurrentTourplan.TourplanPos_Tourplan.ToList().Where(c => c.CompanyAddressID == SelectedOutOrderPos.OutOrder.DeliveryCompanyAddressID).FirstOrDefault();
                if (tourplanPos == null)
                {
                    tourplanPos = TourplanPos.NewACObject(DatabaseApp, CurrentTourplan);
                    tourplanPos.CompanyAddress = SelectedOutOrderPos.OutOrder.DeliveryCompanyAddress;
                    tourplanPos.Company = SelectedOutOrderPos.OutOrder.CustomerCompany;
                    CurrentTourplan.TourplanPos_Tourplan.Add(tourplanPos);
                }
                deliveryNote.TourplanPos = tourplanPos;

                if (_UnSavedUnAssignedOutOrderPos.Contains(CurrentOutOrderPos))
                    _UnSavedUnAssignedOutOrderPos.Remove(CurrentOutOrderPos);

            }
            catch (Exception e)
            {
                string msg = e.Message;
                if (e.InnerException != null && e.InnerException.Message != null)
                    msg += " Inner:" + e.InnerException.Message;

                Messages.LogException("BSOTourPlan", "AssignOutOrderPos", msg);
                return;
            }

            RefreshOutOrderPosList();
            OnPropertyChanged("OutOrderTourPosList");
        }

        /// <summary>
        /// Determines whether [is enabled assign out order pos].
        /// </summary>
        /// <returns><c>true</c> if [is enabled assign out order pos]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledAssignOutOrderPos()
        {
            return CurrentTourplan != null && SelectedOutOrderPos != null;
        }

        /// <summary>
        /// Unassigns the out order pos.
        /// </summary>
        [ACMethodInteraction(OutOrderPos.ClassName, "en{'<'}de{'<'}", 604, true, "SelectedOutOrderTourPos", Description = "Removes the selected sales order position (SelectedOutOrderTourPos) from the current tour by unassigning its delivery note position. Delivery notes that become empty are deleted.")]
        public void UnassignOutOrderPos()
        {
            if (!IsEnabledUnassignOutOrderPos())
                return;
            DeliveryNotePos deliveryNotePos = AssignedOutDeliveryNotePosList.Where(c => c.OutOrderPosID == SelectedOutOrderTourPos.OutOrderPosID).FirstOrDefault();
            if (deliveryNotePos == null)
                return;
            DeliveryNote deliveryNote = deliveryNotePos.DeliveryNote;

            OutOrderPos parentOutOrderPos = null;
            OutOrderPos currentOutOrderPos = deliveryNotePos.OutOrderPos;
            parentOutOrderPos = deliveryNotePos.OutOrderPos.OutOrderPos1_ParentOutOrderPos;

            Msg result = null;
            try
            {
                result = OutDeliveryNoteManager.UnassignOutOrderPos(deliveryNotePos, DatabaseApp);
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

                Messages.LogException("BSOTourPlan", "UnassignOutOrderPos", msg);
                return;
            }

            if (result == null && parentOutOrderPos != null)
            {
                if (!_UnSavedUnAssignedOutOrderPos.Contains(parentOutOrderPos))
                    _UnSavedUnAssignedOutOrderPos.Add(parentOutOrderPos);

                if (!deliveryNote.DeliveryNotePos_DeliveryNote.Any())
                {
                    deliveryNote.TourplanPos = null;
                    _AddedUnsavedDeliveryNotes.Remove(deliveryNote);
                    if (deliveryNote.EntityState != EntityState.Added)
                        deliveryNote.DeleteACObject(DatabaseApp, true);
                }
            }

            //SelectedOutOrderTourPos.Tourplan = null;
            //bool inCache = false;
            //var queryDeliveryNotePos = DatabaseApp.DeliveryNotePos.Where(c => c.OutOrderPosID == SelectedOutOrderTourPos.OutOrderPosID);
            //if (!queryDeliveryNotePos.Any())
            //{
            //    foreach (DeliveryNote deliveryNote2 in _AddedUnsavedDeliveryNotes)
            //    {
            //        foreach (DeliveryNotePos deliveryNotePos2 in deliveryNote2.DeliveryNotePos_DeliveryNote)
            //        {
            //            if ((deliveryNotePos2.OutOrderPos != null) && (deliveryNotePos2.OutOrderPos == SelectedOutOrderTourPos))
            //            {
            //                inCache = true;
            //                deliveryNotePos = deliveryNotePos2;
            //                deliveryNote = deliveryNote2;
            //                break;
            //            }
            //        }
            //    }
            //    if (!inCache)
            //        return;
            //}
            //else
            //{
            //    deliveryNotePos = queryDeliveryNotePos.First();
            //    deliveryNote = deliveryNotePos.DeliveryNote;
            //}

            //deliveryNote.TourplanPos = null;
            //deliveryNotePos.OutOrderPos.MDDelivPosState = DatabaseApp.MDDelivPosState.Where(c => c.MDDelivPosStateIndex == (short)MDDelivPosState.DelivPosStates.NotPlanned).First();
            //deliveryNotePos.OutOrderPos = null;
            //deliveryNote.DeliveryNotePos_DeliveryNote.Remove(deliveryNotePos);
            //if (!inCache)
            //    deliveryNotePos.DeleteACObject(DatabaseApp, true);
            //_AddedUnsavedDeliveryNotes.Remove(deliveryNote);
            //if (!inCache)
            //    deliveryNote.DeleteACObject(DatabaseApp, true);
            RefreshOutOrderPosList();
            OnPropertyChanged("OutOrderTourPosList");
        }

        /// <summary>
        /// Determines whether [is enabled unassign out order pos].
        /// </summary>
        /// <returns><c>true</c> if [is enabled unassign out order pos]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledUnassignOutOrderPos()
        {
            return CurrentTourplan != null && SelectedOutOrderTourPos != null;
        }


        [ACMethodInteraction(DeliveryNote.ClassName, "en{'Filter Sales-Order'}de{'Filter Aufträge'}", 605, false, Description = "Opens a query dialog to filter the list of open sales order positions (OutOrderPosList) and refreshes it afterwards.")]
        public async Task<bool> FilterDialogOutOrderPos()
        {
            if (AccessOutOrderPos == null)
                return false;
            bool result = await AccessOutOrderPos.ShowACQueryDialog();
            if (result)
            {
                RefreshOutOrderPosList();
            }
            return result;
        }


        public void RefreshInOrderPosList(bool forceQueryFromDb = false)
        {
            if (AccessInOrderPos == null)
                return;
            AccessInOrderPos.NavSearch(DatabaseApp);
            OnPropertyChanged("InOrderPosList");
        }

        public void RefreshOutOrderPosList(bool forceQueryFromDb = false)
        {
            if (AccessOutOrderPos == null)
                return;
            AccessOutOrderPos.NavSearch(DatabaseApp);
            OnPropertyChanged("OutOrderPosList");
        }

        #endregion

        #region Execute-Helper-Handlers

        protected override bool HandleExecuteACMethod(out object result, AsyncMethodInvocationMode invocationMode, string acMethodName, core.datamodel.ACClassMethod acClassMethod, params object[] acParameter)
        {
            result = null;
            switch (acMethodName)
            {
                case nameof(Save):
                    Save();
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
                case nameof(AssignOutOrderPos):
                    AssignOutOrderPos();
                    return true;
                case nameof(IsEnabledAssignOutOrderPos):
                    result = IsEnabledAssignOutOrderPos();
                    return true;
                case nameof(UnassignOutOrderPos):
                    UnassignOutOrderPos();
                    return true;
                case nameof(IsEnabledUnassignOutOrderPos):
                    result = IsEnabledUnassignOutOrderPos();
                    return true;
                case nameof(FilterDialogOutOrderPos):
                    result = FilterDialogOutOrderPos();
                    return true;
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
                    return new string[] { nameof(ACState), nameof(SelectedTourplan) };
                #endregion

                #region Delete
                case nameof(Delete):
                case nameof(IsEnabledDelete):
                    return new string[] { nameof(CurrentTourplan) };
                #endregion

                #region InOrderPos
                case nameof(AssignInOrderPos):
                case nameof(IsEnabledAssignInOrderPos):
                    return new string[] { nameof(CurrentTourplan), nameof(CurrentInOrderTourPos) };
                case nameof(UnassignInOrderPos):
                case nameof(IsEnabledUnassignInOrderPos):
                    return new string[] { nameof(CurrentTourplan), nameof(CurrentInOrderTourPos) };
                case nameof(FilterDialogInOrderPos):
                    return new string[] { nameof(InitState) };
                #endregion

                #region OutOrderPos
                case nameof(AssignOutOrderPos):
                case nameof(IsEnabledAssignOutOrderPos):
                    return new string[] { nameof(CurrentTourplan), nameof(CurrentOutOrderTourPos) };
                case nameof(UnassignOutOrderPos):
                case nameof(IsEnabledUnassignOutOrderPos):
                    return new string[] { nameof(CurrentTourplan), nameof(CurrentOutOrderTourPos) };
                case nameof(FilterDialogOutOrderPos):
                    return new string[] { nameof(InitState) };
                #endregion
            }
            return base.GetPropsToObserveForIsEnabled(acMethodName);
        }

        #endregion


    }

    /// <summary>
    /// Class InOrderPosEqualityComparer
    /// </summary>
    public class InOrderPosEqualityComparer : IEqualityComparer<InOrderPos>
    {
        /// <summary>
        /// Equalses the specified val1.
        /// </summary>
        /// <param name="val1">The val1.</param>
        /// <param name="val2">The val2.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise</returns>
        public bool Equals(InOrderPos val1, InOrderPos val2)
        {
            if (val1.InOrderPosID == val2.InOrderPosID)
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        /// <summary>
        /// Returns a hash code for this instance.
        /// </summary>
        /// <param name="val">The val.</param>
        /// <returns>A hash code for this instance, suitable for use in hashing algorithms and data structures like a hash table.</returns>
        public int GetHashCode(InOrderPos val)
        {
            return val.InOrderPosID.GetHashCode();
        }
    }

    /// <summary>
    /// Class OutOrderPosEqualityComparer
    /// </summary>
    public class OutOrderPosEqualityComparer : IEqualityComparer<OutOrderPos>
    {
        /// <summary>
        /// Equalses the specified val1.
        /// </summary>
        /// <param name="val1">The val1.</param>
        /// <param name="val2">The val2.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise</returns>
        public bool Equals(OutOrderPos val1, OutOrderPos val2)
        {
            if (val1.OutOrderPosID == val2.OutOrderPosID)
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        /// <summary>
        /// Returns a hash code for this instance.
        /// </summary>
        /// <param name="val">The val.</param>
        /// <returns>A hash code for this instance, suitable for use in hashing algorithms and data structures like a hash table.</returns>
        public int GetHashCode(OutOrderPos val)
        {
            return val.OutOrderPosID.GetHashCode();
        }
    }
}
