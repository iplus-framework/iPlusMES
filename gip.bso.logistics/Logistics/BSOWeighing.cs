// Copyright (c) 2024, gipSoft d.o.o.
// Licensed under the GNU GPLv3 License. See LICENSE file in the project root for full license information.
﻿// ***********************************************************************
// Assembly         : gip.bso.logistics
// Author           : APinter
// Created          : 07.08.2018
//
// ***********************************************************************
// <copyright file="BSOWeighing.cs" company="gip mbh, Oftersheim, Germany">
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
using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;

namespace gip.bso.logistics.Logistics
{

    /// <summary>
    /// Businessobject or App for managing weighings (Weighing records).
    /// A weighing is a weight capture event which can be assigned to a Picking (picking order),
    /// a Purchase Order (InOrder), a Sales Order (OutOrder), a Lab Order or a Visitor Voucher.
    /// To search records enter filter values in the filter properties: FilterWeighingNo (weighing number),
    /// FilterIsPicking/FilterPickingNo, FilterIsInOrder/FilterInOrderNo, FilterIsOutOrder/FilterOutOrderNo,
    /// FilterIsLabOrder/FilterLabOrderNo, FilterIsVisitorVoucher/FilterVisitorVoucherNo and
    /// SelectedFilterWeighingState (weighing status).
    /// Changing any filter automatically executes the Search() method and refreshes the WeighingList property.
    /// Then call the NavigateFirst() method to set CurrentWeighing with the first record in the list.
    /// CurrentWeighing is used to display the currently selected record, SelectedWeighing is the row selected in the list.
    /// The ChangeWeighingState() method sets the weighing state (WeighingState) of all rows which are
    /// marked with the IsSelected checkbox in the WeighingList to the state chosen in the SelectedToWeighingState property.
    /// The Save() method persists the changes in the database, the UndoSave() method discards them.
    /// The Load() method reloads the selected weighing with fresh database data if another user has made changes in the background.
    /// The NavigateToPicking(), NavigateToInOrder(), NavigateToOutOrder(), NavigateToLabOrder() and
    /// NavigateToVisitorVoucher() methods open the order document (Picking, Purchase Order, Sales Order,
    /// Lab Order or Visitor Voucher) to which the selected weighing is assigned.
    /// The DeliveryNote property returns the delivery note of the purchase order and the DeliveryNote2 property
    /// the delivery note of the visitor voucher of the selected weighing.
    /// Visit the https://github.com/search?q=org%3Aiplus-framework%20BSOWeighing&amp;type=code on github to read the source code and get a full understanding, or use the github MCP API and search for the class name.
    /// </summary>
    [ACClassInfo(Const.PackName_VarioLogistics, "en{'Weighing'}de{'Wägung'}", Global.ACKinds.TACBSO, Global.ACStorableTypes.NotStorable, true, true, Const.QueryPrefix + "Weighing",
        Description = @"Businessobject or App for managing weighings (Weighing records).
        A weighing is a weight capture event which can be assigned to a Picking (picking order), a Purchase Order (InOrder), a Sales Order (OutOrder), a Lab Order or a Visitor Voucher.
        To search records enter filter values in the filter properties: FilterWeighingNo (weighing number), FilterIsPicking/FilterPickingNo, FilterIsInOrder/FilterInOrderNo, FilterIsOutOrder/FilterOutOrderNo, FilterIsLabOrder/FilterLabOrderNo, FilterIsVisitorVoucher/FilterVisitorVoucherNo and SelectedFilterWeighingState (weighing status).
        Changing any filter automatically executes the Search() method and refreshes the WeighingList property.
        Then call the NavigateFirst() method to set CurrentWeighing with the first record in the list.
        CurrentWeighing is used to display the currently selected record, SelectedWeighing is the row selected in the list.
        The ChangeWeighingState() method sets the weighing state (WeighingState) of all rows which are marked with the IsSelected checkbox in the WeighingList to the state chosen in the SelectedToWeighingState property.
        The Save() method persists the changes in the database, the UndoSave() method discards them.
        The Load() method reloads the selected weighing with fresh database data if another user has made changes in the background.
        The NavigateToPicking(), NavigateToInOrder(), NavigateToOutOrder(), NavigateToLabOrder() and NavigateToVisitorVoucher() methods open the order document (Picking, Purchase Order, Sales Order, Lab Order or Visitor Voucher) to which the selected weighing is assigned.
        The DeliveryNote property returns the delivery note of the purchase order and the DeliveryNote2 property the delivery note of the visitor voucher of the selected weighing.
        Visit the https://github.com/search?q=org%3Aiplus-framework%20BSOWeighing&type=code on github to read the source code and get a full understanding, or use the github MCP API and search for the class name.
        ")]
    public class BSOWeighing : ACBSOvbNav
    {
        #region c´tors
        public BSOWeighing(core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
            : base(acType, content, parentACObject, parameter, acIdentifier)
        {
        }

        public override bool ACInit(Global.ACStartTypes startChildMode = Global.ACStartTypes.Automatic)
        {
            if (!base.ACInit(startChildMode))
                return false;
            Search();
            return true;
        }

        public override async Task<bool> ACDeInit(bool deleteACClassTask = false)
        {
            //CurrentWeighing.InOrderPos.DeliveryNotePos_InOrderPos.FirstOrDefault().DeliveryNote
            if (_AccessPrimary != null)
                _AccessPrimary.NavSearchExecuting -= _AccessPrimary_NavSearchExecuting;
           
            bool result = await base.ACDeInit(deleteACClassTask);

            if (_AccessPrimary != null)
            {
                await _AccessPrimary.ACDeInit(false);
                _AccessPrimary = null;
            }
            return result;
        }

        #endregion

        #region BSO->ACProperty

        #region BSO->ACProperty-> Filter

        /// <summary>
        /// Source Property: 
        /// </summary>
        private bool _FilterSelectAll;
        [ACPropertyInfo(999, nameof(FilterSelectAll), ConstApp.SelectAll, Description = "Selects or deselects all rows in the weighing list (IsSelected checkbox).")]
        public bool FilterSelectAll
        {
            get
            {
                return _FilterSelectAll;
            }
            set
            {
                if (_FilterSelectAll != value)
                {
                    _FilterSelectAll = value;
                    OnPropertyChanged(nameof(FilterSelectAll));

                    foreach (var item in WeighingList)
                        item.IsSelected = value;

                    OnPropertyChanged(nameof(WeighingList));
                }
            }
        }

        public const string cEWeighingNoProperty = nameof(Weighing.WeighingNo);
        [ACPropertyInfo(999, "Filter", ConstApp.Weighing, Description = "Filter for the weighing number. Changing the filter automatically refreshes the weighing list.")]
        public string FilterWeighingNo
        {
            get
            {
                return AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingNoProperty);
            }
            set
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingNoProperty);
                if (tmp != value)
                {
                    AccessPrimary.NavACQueryDefinition.SetSearchValue<string>(cEWeighingNoProperty, value);
                    OnPropertyChanged();
                }
            }
        }

        #region BSO->ACProperty-> Filter -> Weighing data

        public const string cEWeighingIdentNrProperty = nameof(Weighing.IdentNr);
        [ACPropertyInfo(999, "Filter", "en{'Weighing-ID'}de{'Wägeidentnr.'}")]
        public string FilterIdentNr
        {
            get
            {
                return AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingIdentNrProperty);
            }
            set
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingIdentNrProperty);
                if (tmp != value)
                {
                    AccessPrimary.NavACQueryDefinition.SetSearchValue<string>(cEWeighingIdentNrProperty, value);
                    OnPropertyChanged();
                }
            }
        }

        public const string cEWeighingIdentNr2Property = nameof(Weighing.IdentNr2);
        [ACPropertyInfo(999, "Filter", "en{'Weighing-ID2'}de{'Wägeidentnr.2'}")]
        public string FilterIdentNr2
        {
            get
            {
                return AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingIdentNr2Property);
            }
            set
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingIdentNr2Property);
                if (tmp != value)
                {
                    AccessPrimary.NavACQueryDefinition.SetSearchValue<string>(cEWeighingIdentNr2Property, value);
                    OnPropertyChanged();
                }
            }
        }

        public const string cEWeighingStartDateProperty = nameof(Weighing.StartDate);
        [ACPropertyInfo(999, "Filter", "en{'Start weighing from'}de{'Start Wägung von'}")]
        public DateTime? FilterStartDate
        {
            get
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingStartDateProperty, Global.LogicalOperators.greaterThanOrEqual);
                if (String.IsNullOrEmpty(tmp))
                    return null;
                return AccessPrimary.NavACQueryDefinition.GetSearchValue<DateTime>(cEWeighingStartDateProperty, Global.LogicalOperators.greaterThanOrEqual);
            }
            set
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingStartDateProperty, Global.LogicalOperators.greaterThanOrEqual);
                if (String.IsNullOrEmpty(tmp))
                {
                    if (value.HasValue)
                    {
                        AccessPrimary.NavACQueryDefinition.SetSearchValue<DateTime>(cEWeighingStartDateProperty, Global.LogicalOperators.greaterThanOrEqual, value.Value);
                        OnPropertyChanged();
                    }
                }
                else
                {
                    if (value.HasValue)
                    {
                        DateTime tmpdt = AccessPrimary.NavACQueryDefinition.GetSearchValue<DateTime>(cEWeighingStartDateProperty, Global.LogicalOperators.greaterThanOrEqual);
                        if (tmpdt != value.Value)
                        {
                            AccessPrimary.NavACQueryDefinition.SetSearchValue(cEWeighingStartDateProperty, Global.LogicalOperators.greaterThanOrEqual, value.Value);
                            OnPropertyChanged();
                        }
                    }
                    else
                    {
                        AccessPrimary.NavACQueryDefinition.SetSearchValue(cEWeighingStartDateProperty, Global.LogicalOperators.greaterThanOrEqual, "");
                        OnPropertyChanged();
                    }
                }
            }
        }

        public const string cEWeighingEndDateProperty = nameof(Weighing.EndDate);
        [ACPropertyInfo(999, "Filter", "en{'End weighing to'}de{'Ende Wägung bis'}")]
        public DateTime? FilterEndDate
        {
            get
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingEndDateProperty, Global.LogicalOperators.lessThanOrEqual);
                if (String.IsNullOrEmpty(tmp))
                    return null;
                return AccessPrimary.NavACQueryDefinition.GetSearchValue<DateTime>(cEWeighingEndDateProperty, Global.LogicalOperators.lessThanOrEqual);
            }
            set
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingEndDateProperty, Global.LogicalOperators.lessThanOrEqual);
                if (String.IsNullOrEmpty(tmp))
                {
                    if (value.HasValue)
                    {
                        AccessPrimary.NavACQueryDefinition.SetSearchValue<DateTime>(cEWeighingEndDateProperty, Global.LogicalOperators.lessThanOrEqual, value.Value);
                        OnPropertyChanged();
                    }
                }
                else
                {
                    if (value.HasValue)
                    {
                        DateTime tmpdt = AccessPrimary.NavACQueryDefinition.GetSearchValue<DateTime>(cEWeighingEndDateProperty, Global.LogicalOperators.lessThanOrEqual);
                        if (tmpdt != value.Value)
                        {
                            AccessPrimary.NavACQueryDefinition.SetSearchValue(cEWeighingEndDateProperty, Global.LogicalOperators.lessThanOrEqual, value.Value);
                            OnPropertyChanged();
                        }
                    }
                    else
                    {
                        AccessPrimary.NavACQueryDefinition.SetSearchValue(cEWeighingEndDateProperty, Global.LogicalOperators.lessThanOrEqual, "");
                        OnPropertyChanged();
                    }
                }
            }
        }

        #endregion

        #region BSO->ACProperty-> Filter -> Scale
        // The scale (VBiACClassID) references an ACClass in the IPlus-Context, therefore
        // these filters cannot be applied through the query definition and are evaluated
        // in _AccessPrimary_NavSearchExecuting instead.
        private string _FilterACUrlComponent;
        [ACPropertyInfo(999, "Filter", "en{'Scale (ACUrl)'}de{'Waage (ACUrl)'}")]
        public string FilterACUrlComponent
        {
            get
            {
                return _FilterACUrlComponent;
            }
            set
            {
                if (_FilterACUrlComponent != value)
                {
                    _FilterACUrlComponent = value;
                    OnPropertyChanged();
                }
            }
        }

        private string _FilterACCaption;
        [ACPropertyInfo(999, "Filter", "en{'Scale'}de{'Waage'}")]
        public string FilterACCaption
        {
            get
            {
                return _FilterACCaption;
            }
            set
            {
                if (_FilterACCaption != value)
                {
                    _FilterACCaption = value;
                    OnPropertyChanged();
                }
            }
        }

        #endregion

        #region BSO->ACProperty-> Filter -> Picking
        //public const string cEWeighingPickingPosProperty = nameof(Weighing.PickingPosID);
        private bool? _FilterIsPicking;
        [ACPropertyInfo(999, "Filter", ConstApp.Picking, Description = "Filter: show only weighings which are assigned to a picking order.")]
        public bool? FilterIsPicking
        {
            get
            {
                return _FilterIsPicking;
            }
            set
            {
                if (_FilterIsPicking != value)
                {
                    _FilterIsPicking = value;
                    OnPropertyChanged();
                }
            }
        }

        public const string cEWeighingPickingNoProperty = nameof(PickingPos) + "\\" + nameof(Picking) + "\\" + nameof(Picking.PickingNo);
        [ACPropertyInfo(999, "Filter", ConstApp.PickingNo, Description = "Filter for the picking number of the picking order assigned to the weighing. Changing the filter automatically refreshes the weighing list.")]
        public string FilterPickingNo
        {
            get
            {
                return AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingPickingNoProperty);
            }
            set
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingPickingNoProperty);
                if (tmp != value)
                {
                    AccessPrimary.NavACQueryDefinition.SetSearchValue<string>(cEWeighingPickingNoProperty, value);
                    OnPropertyChanged();
                }
            }
        }

        #endregion

        #region BSO->ACProperty-> Filter -> InOrder

        //public const string cEWeighingInOrderPosProperty = nameof(Weighing) + "\\" + nameof(Weighing.InOrderPosID);
        private bool? _FilterIsInOrder;
        [ACPropertyInfo(999, "Filter", "en{'Purchase Order'}de{'Bestellung'}", Description = "Filter: show only weighings which are assigned to a purchase order.")]
        public bool? FilterIsInOrder
        {
            get
            {
                return _FilterIsInOrder;
            }
            set
            {
                if (_FilterIsInOrder != value)
                {
                    _FilterIsInOrder = value;
                    OnPropertyChanged();
                }
            }
        }

        public const string cEWeighingInOrderNoProperty = nameof(InOrderPos) + "\\" + nameof(InOrder) + "\\" + nameof(InOrder.InOrderNo);
        [ACPropertyInfo(999, "Filter", "en{'Purchase Order Number'}de{'Bestellnummer'}", Description = "Filter for the purchase order number assigned to the weighing. Changing the filter automatically refreshes the weighing list.")]
        public string FilterInOrderNo
        {
            get
            {
                return AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingInOrderNoProperty);
            }
            set
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingInOrderNoProperty);
                if (tmp != value)
                {
                    AccessPrimary.NavACQueryDefinition.SetSearchValue<string>(cEWeighingInOrderNoProperty, value);
                    OnPropertyChanged();
                }
            }
        }
        #endregion

        #region BSO->ACProperty-> Filter -> OutOrder
        //public const string cEWeighingOutOrderPosProperty = nameof(Weighing) + "\\" + nameof(Weighing.OutOrderPosID);
        private bool? _FilterIsOutOrder;
        [ACPropertyInfo(999, "Filter", "en{'Sales Order'}de{'Kundenauftrag'}", Description = "Filter: show only weighings which are assigned to a sales order.")]
        public bool? FilterIsOutOrder
        {
            get
            {
                return _FilterIsOutOrder;
            }
            set
            {
                if (_FilterIsOutOrder != value)
                {
                    _FilterIsOutOrder = value;
                    OnPropertyChanged();
                }
            }
        }
        public const string cEWeighingOutOrderNoProperty = nameof(OutOrderPos) + "\\" + nameof(OutOrder) + "\\" + nameof(OutOrder.OutOrderNo);
        [ACPropertyInfo(999, "Filter", "en{'Sales Order Number'}de{'Kundennummer'}", Description = "Filter for the sales order number assigned to the weighing. Changing the filter automatically refreshes the weighing list.")]
        public string FilterOutOrderNo
        {
            get
            {
                return AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingOutOrderNoProperty);
            }
            set
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingOutOrderNoProperty);
                if (tmp != value)
                {
                    AccessPrimary.NavACQueryDefinition.SetSearchValue<string>(cEWeighingOutOrderNoProperty, value);
                    OnPropertyChanged();
                }
            }
        }
        #endregion

        #region BSO->ACProperty-> Filter -> LabOrder
        //public const string cEWeighingLabOrderPosProperty = nameof(Weighing) + "\\" + nameof(Weighing.LabOrderPosID);
        private bool? _FilterIsLabOrder;
        [ACPropertyInfo(999, "Filter", "en{'Lab Report'}de{'Laborauftrag'}", Description = "Filter: show only weighings which are assigned to a lab order.")]
        public bool? FilterIsLabOrder
        {
            get
            {
                return _FilterIsLabOrder;
            }
            set
            {
                if (_FilterIsLabOrder != value)
                {
                    _FilterIsLabOrder = value;
                    OnPropertyChanged();
                }
            }
        }

        public const string cEWeighingLabOrderNoProperty = nameof(LabOrderPos) + "\\" + nameof(LabOrder) + "\\" + nameof(LabOrder.LabOrderNo);
        [ACPropertyInfo(999, "Filter", "en{'Lab Report Number'}de{'Laborauftrag Nummer'}", Description = "Filter for the lab order number assigned to the weighing. Changing the filter automatically refreshes the weighing list.")]
        public string FilterLabOrderNo
        {
            get
            {
                return AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingLabOrderNoProperty);
            }
            set
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingLabOrderNoProperty);
                if (tmp != value)
                {
                    AccessPrimary.NavACQueryDefinition.SetSearchValue<string>(cEWeighingLabOrderNoProperty, value);
                    OnPropertyChanged();
                }
            }
        }

        #endregion

        #region BSO->ACProperty-> Filter -> VisitorVoucher
        // public const string cEWeighingVisitorVoucherProperty = nameof(Weighing) + "\\" + nameof(Weighing.VisitorVoucherID);
        private bool? _FilterIsVisitorVoucher;
        [ACPropertyInfo(999, "Filter", "en{'Visitor Voucher'}de{'Besucher Beleg'}", Description = "Filter: show only weighings which are assigned to a visitor voucher.")]
        public bool? FilterIsVisitorVoucher
        {
            get
            {
                return _FilterIsVisitorVoucher;
            }
            set
            {
                if (_FilterIsVisitorVoucher != value)
                {
                    _FilterIsVisitorVoucher = value;
                    OnPropertyChanged();
                }
            }
        }

        public const string cEWeighingVisitorVoucherNoProperty = nameof(VisitorVoucher) + "\\" + nameof(VisitorVoucher.VisitorVoucherNo);
        [ACPropertyInfo(999, "Filter", "en{'Visitor Voucher No.'}de{'Besucherbeleg-Nr.'}", Description = "Filter for the visitor voucher number assigned to the weighing. Changing the filter automatically refreshes the weighing list.")]
        public string FilterVisitorVoucherNo
        {
            get
            {
                return AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingVisitorVoucherNoProperty);
            }
            set
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(cEWeighingVisitorVoucherNoProperty);
                if (tmp != value)
                {
                    AccessPrimary.NavACQueryDefinition.SetSearchValue<string>(cEWeighingVisitorVoucherNoProperty, value);
                    OnPropertyChanged();
                }
            }
        }
        #endregion

        #region BSO->ACProperty-> Filter -> FilterWeighingState
        public const string FilterWeighingState = "FilterWeighingState";

        private ACValueItem _SelectedFilterWeighingState;
        /// <summary>
        /// Selected property for ACValueItem
        /// </summary>
        /// <value>The selected FilterWeighingState</value>
        [ACPropertySelected(9999, nameof(FilterWeighingState), "en{'Status'}de{'Status'}", Description = "Filter for the weighing status. Changing the filter automatically refreshes the weighing list.")]
        public ACValueItem SelectedFilterWeighingState
        {
            get
            {
                return _SelectedFilterWeighingState;
            }
            set
            {
                if (_SelectedFilterWeighingState != value)
                {
                    _SelectedFilterWeighingState = value;
                    WeighingStateEnum? weigingState = null;
                    if (value != null)
                    {
                        weigingState = (WeighingStateEnum?)value.Value;
                    }
                    ACFilterItem filterItem = AccessPrimary.NavACQueryDefinition.ACFilterColumns.Where(c => c.PropertyName == nameof(Weighing.StateIndex)).FirstOrDefault();
                    if (filterItem != null)
                    {
                        if (value == null)
                        {
                            filterItem.SearchWord = null;
                        }
                        else
                        {
                            filterItem.SetSearchValue<short>((short)weigingState);
                        }
                    }
                    OnPropertyChanged(nameof(SelectedFilterWeighingState));
                }
            }
        }


        private List<ACValueItem> _FilterWeighingStateList;
        /// <summary>
        /// List property for ACValueItem
        /// </summary>
        /// <value>The FilterWeighingState list</value>
        [ACPropertyList(9999, nameof(FilterWeighingState), Description = "List of possible weighing states for the status filter.")]
        public List<ACValueItem> FilterWeighingStateList
        {
            get
            {
                if (_FilterWeighingStateList == null)
                    _FilterWeighingStateList = LoadFilterWeighingStateList();
                return _FilterWeighingStateList;
            }
        }

        private List<ACValueItem> LoadFilterWeighingStateList()
        {
            ACValueItemList list = null;
            gip.core.datamodel.ACClass enumClass = Database.ContextIPlus.GetACType(typeof(WeighingStateEnum));
            if (enumClass != null && enumClass.ACValueListForEnum != null)
                list = enumClass.ACValueListForEnum;
            else
                list = new ACValueListWeighingStateEnum();
            return list;

        }
        #endregion

        #region BSO->ACProperty-> Filter -> ToWeighingState
        public const string ToWeighingState = "ToWeighingState";

        private ACValueItem _SelectedToWeighingState;
        /// <summary>
        /// Selected property for ACValueItem
        /// </summary>
        /// <value>The selected ToWeighingState</value>
        [ACPropertySelected(9999, nameof(ToWeighingState), "en{'Status'}de{'Status'}", Description = "Target weighing state which is applied to the selected rows by the Change Weighing state command.")]
        public ACValueItem SelectedToWeighingState
        {
            get
            {
                return _SelectedToWeighingState;
            }
            set
            {
                if (_SelectedToWeighingState != value)
                {
                    _SelectedToWeighingState = value;
                    OnPropertyChanged(nameof(SelectedToWeighingState));
                }
            }
        }


        private List<ACValueItem> _ToWeighingStateList;
        /// <summary>
        /// List property for ACValueItem
        /// </summary>
        /// <value>The ToWeighingState list</value>
        [ACPropertyList(9999, nameof(ToWeighingState), Description = "List of possible weighing states for the target state selection.")]
        public List<ACValueItem> ToWeighingStateList
        {
            get
            {
                if (_ToWeighingStateList == null)
                    _ToWeighingStateList = LoadToWeighingStateList();
                return _ToWeighingStateList;
            }
        }

        private List<ACValueItem> LoadToWeighingStateList()
        {
            ACValueItemList list = null;
            gip.core.datamodel.ACClass enumClass = Database.ContextIPlus.GetACType(typeof(WeighingStateEnum));
            if (enumClass != null && enumClass.ACValueListForEnum != null)
                list = enumClass.ACValueListForEnum;
            else
                list = new ACValueListWeighingStateEnum();
            return list;

        }
        #endregion

        #endregion

        #region Weighing
        public override IAccessNav AccessNav { get { return AccessPrimary; } }

        ACAccessNav<Weighing> _AccessPrimary;

        /// <summary>
        /// Gets the access primary
        /// </summary>
        /// <value>Access primary</value>
        [ACPropertyAccessPrimary(690, "Weighing", Description = "Primary navigation access for Weighing records with default filters and sorting.")]
        public ACAccessNav<Weighing> AccessPrimary
        {
            get
            {
                if (_AccessPrimary == null && ACType != null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQueryByClass(null, PrimaryNavigationquery(), ACType.ACIdentifier);
                    if (navACQueryDefinition != null)
                    {
                        navACQueryDefinition.CheckAndReplaceColumnsIfDifferent(NavigationqueryDefaultFilter, NavigationqueryDefaultSort);
                        ResetWeighingDataFilters(navACQueryDefinition);
                    }
                    _AccessPrimary = navACQueryDefinition.NewAccessNav<Weighing>(nameof(Weighing), this);
                    _AccessPrimary.NavSearchExecuting += _AccessPrimary_NavSearchExecuting;
                }
                return _AccessPrimary;
            }
        }

        /// <summary>
        /// Clears the weighing data filters after the query definition has been initialized.
        /// The framework persists the SearchWords of the query definition in the ACClassConfig-Table
        /// and restores them on the next start, therefore the filters would remember their last
        /// used values. These filters shall always start empty instead.
        /// </summary>
        protected virtual void ResetWeighingDataFilters(ACQueryDefinition queryDefinition)
        {
            if (queryDefinition == null)
                return;
            queryDefinition.SetSearchValue<string>(cEWeighingIdentNrProperty, "");
            queryDefinition.SetSearchValue<string>(cEWeighingIdentNr2Property, "");
            queryDefinition.SetSearchValue<string>(cEWeighingStartDateProperty, Global.LogicalOperators.greaterThanOrEqual, "");
            queryDefinition.SetSearchValue<string>(cEWeighingEndDateProperty, Global.LogicalOperators.lessThanOrEqual, "");
        }

        protected virtual List<ACFilterItem> NavigationqueryDefaultFilter
        {
            get
            {
                return new List<ACFilterItem>()
                {
                    new ACFilterItem(Global.FilterTypes.filter, Weighing.NoColumnName, Global.LogicalOperators.contains, Global.Operators.and, null, true, true),
                    new ACFilterItem(Global.FilterTypes.filter, nameof(Weighing.StateIndex), Global.LogicalOperators.equal, Global.Operators.and, null, true),

                    // Weighing data
                    new ACFilterItem(Global.FilterTypes.filter, cEWeighingIdentNrProperty, Global.LogicalOperators.contains, Global.Operators.and, "", true),
                    new ACFilterItem(Global.FilterTypes.filter, cEWeighingIdentNr2Property, Global.LogicalOperators.contains, Global.Operators.and, "", true),
                    new ACFilterItem(Global.FilterTypes.filter, cEWeighingStartDateProperty, Global.LogicalOperators.greaterThanOrEqual, Global.Operators.and, "", true),
                    new ACFilterItem(Global.FilterTypes.filter, cEWeighingEndDateProperty, Global.LogicalOperators.lessThanOrEqual, Global.Operators.and, "", true),

                    // PickingPos
                    new ACFilterItem(Global.FilterTypes.filter, cEWeighingPickingNoProperty, Global.LogicalOperators.contains, Global.Operators.or, "", true),

                    // InOrderPos
                    new ACFilterItem(Global.FilterTypes.filter, cEWeighingInOrderNoProperty, Global.LogicalOperators.contains, Global.Operators.or, "", true),

                    // OutOrderPos
                    new ACFilterItem(Global.FilterTypes.filter, cEWeighingOutOrderNoProperty, Global.LogicalOperators.contains, Global.Operators.or, "", true),

                    // LabOrderPos
                    new ACFilterItem(Global.FilterTypes.filter, cEWeighingLabOrderNoProperty, Global.LogicalOperators.contains, Global.Operators.or, "", true),

                    // VisitorVoucher
                    new ACFilterItem(Global.FilterTypes.filter, cEWeighingVisitorVoucherNoProperty, Global.LogicalOperators.contains, Global.Operators.or, "", true),
                };
            }
        }

        protected virtual List<ACSortItem> NavigationqueryDefaultSort
        {
            get
            {
                return new List<ACSortItem>()
                {
                    new ACSortItem(Weighing.NoColumnName, Global.SortDirections.descending, true)
                };
            }
        }

        /// <summary>
        /// Gets or sets the selected weighing object.
        /// </summary>
        /// <value>The selected weighing object</value>
        [ACPropertySelected(600, "Weighing", Description = "The weighing row currently selected in the weighing list.")]
        public Weighing SelectedWeighing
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
                AccessPrimary.SelectedNavObject = value;
                OnPropertyChanged("SelectedWeighing");
                OnPropertyChanged("DeliveryNote");
            }
        }

        /// <summary>
        /// Gets or sets the selected weighing object
        /// </summary>
        /// <value>The current weighing object</value>
        [ACPropertyCurrent(601, "Weighing", Description = "The currently loaded weighing record which is displayed and edited in the detail form.")]
        public Weighing CurrentWeighing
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
                AccessPrimary.CurrentNavObject = value;
                OnPropertyChanged("CurrentWeighing");
                OnPropertyChanged("DeliveryNote");
            }
        }

        /// <summary>
        /// Gets the weighing list
        /// </summary>
        /// <value>The weighing list</value>
        [ACPropertyList(602, "Weighing", Description = "The result list of the weighing search.")]
        public IEnumerable<Weighing> WeighingList
        {
            get
            {
                if (AccessPrimary == null)
                    return null;
                return AccessPrimary.NavList;
            }
        }

        private IQueryable<Weighing> _AccessPrimary_NavSearchExecuting(IQueryable<Weighing> result)
        {

            if (result != null)
            {
                result.Include(c => c.VisitorVoucher)
                    .Include("InOrderPos.DeliveryNotePos_InOrderPos.DeliveryNote")
                    .Include("VisitorVoucherPos.DeliveryNotePos_VisitorVoucherPos.DeliveryNote")
                    .Include("PickingPos.Picking")
                    .Include("LabOrderPos.LabOrder");
            }
            // The scale is stored only as VBiACClassID (ACClass of the IPlus-Context),
            // therefore the ACUrlComponent/ACCaption filters have to be resolved to scale IDs first.
            if (!String.IsNullOrEmpty(FilterACUrlComponent) || !String.IsNullOrEmpty(FilterACCaption))
            {
                List<Guid> usedScaleIDs = DatabaseApp.Weighing
                    .Where(c => c.VBiACClassID != null)
                    .Select(c => c.VBiACClassID.Value)
                    .Distinct()
                    .ToList();
                if (usedScaleIDs.Any())
                {
                    List<core.datamodel.ACClass> scales = DatabaseApp.ContextIPlus.ACClass
                        .Where(c => usedScaleIDs.Contains(c.ACClassID))
                        .ToList();
                    Guid[] matchingScaleIDs = scales
                        .Where(c =>
                            (String.IsNullOrEmpty(FilterACUrlComponent) || (c.ACUrlComponent ?? "").IndexOf(FilterACUrlComponent, StringComparison.CurrentCultureIgnoreCase) >= 0)
                            && (String.IsNullOrEmpty(FilterACCaption) || (c.ACCaption ?? "").IndexOf(FilterACCaption, StringComparison.CurrentCultureIgnoreCase) >= 0))
                        .Select(c => c.ACClassID)
                        .ToArray();
                    result = result.Where(c => c.VBiACClassID != null && matchingScaleIDs.Contains(c.VBiACClassID.Value));
                }
                else
                    result = result.Where(c => false);
            }

            return result
                .Where(c =>

                    (FilterIsPicking == null || (FilterIsPicking == true && c.PickingPosID != null) || (FilterIsPicking == false && c.PickingPosID == null))
                    && (FilterIsInOrder == null || (FilterIsInOrder == true && c.InOrderPosID != null) || (FilterIsInOrder == false && c.InOrderPosID == null))
                    && (FilterIsOutOrder == null || (FilterIsOutOrder == true && c.OutOrderPosID != null) || (FilterIsOutOrder == false && c.OutOrderPosID == null))
                    && (FilterIsLabOrder == null || (FilterIsLabOrder == true && c.LabOrderPosID != null) || (FilterIsLabOrder == false && c.LabOrderPosID == null))
                    && (FilterIsVisitorVoucher == null || (FilterIsVisitorVoucher == true && c.VisitorVoucherID != null) || (FilterIsVisitorVoucher == false && c.VisitorVoucherID == null))

                );
        }

        #endregion

        #region DeliveryNote

        [ACPropertyInfo(603, DeliveryNote.ClassName, "en{'Delivery Note'}de{'Lieferschein'}", Description = "Delivery note of the purchase order position of the selected weighing.")]
        public DeliveryNote DeliveryNote
        {
            get
            {
                if (SelectedWeighing != null)
                {
                    return SelectedWeighing.InOrderPos?.DeliveryNotePos_InOrderPos.FirstOrDefault().DeliveryNote;
                }
                return null;
            }
        }

        [ACPropertyInfo(604, DeliveryNote.ClassName, "en{'Delivery Note'}de{'Lieferschein'}", Description = "Delivery note of the visitor voucher of the selected weighing.")]
        public DeliveryNote DeliveryNote2
        {
            get
            {
                if (SelectedWeighing != null)
                {
                    return SelectedWeighing.VisitorVoucher?.DeliveryNote_VisitorVoucher.FirstOrDefault();
                }
                return null;
            }
        }
        #endregion


        #endregion

        #region BSO->ACMethod

        [ACMethodCommand("Weighing", "en{'Search'}de{'Suchen'}", (short)MISort.Search, Description =
                         "Executes the search with the current filter values and refreshes the weighing list.")]
        public void Search()
        {
            if (AccessPrimary != null)
                AccessPrimary.NavSearch(DatabaseApp);
            OnPropertyChanged("WeighingList");
            OnPropertyChanged("DeliveryNote");
            OnPropertyChanged("DeliveryNot2");
        }

        /// <summary>
        /// Loads this instance
        /// </summary>
        [ACMethodInteraction("Weighing", "en{'Load'}de{'Laden'}", (short)MISort.Load, false, "SelectedWeighing", Global.ACKinds.MSMethodPrePost, Description =
                         "Reloads the selected weighing with fresh database data if another user has made changes in the background.")]
        public void Load(bool requery = false)
        {
            if (!PreExecute("Load"))
                return;
            LoadEntity<Weighing>(requery, () => SelectedWeighing, () => CurrentWeighing, c => CurrentWeighing = c,
                DatabaseApp.Weighing
                .Include("InOrderPos.DeliveryNotePos_InOrderPos.DeliveryNote")
                .Where(c => c.WeighingID == SelectedWeighing.WeighingID));
            PostExecute("Weighing");
        }

        public bool IsEnabledLoad()
        {
            return SelectedWeighing != null;
        }


        /// <summary>
        /// Source Property: ChangeWeighingState
        /// </summary>
        [ACMethodInfo(nameof(ChangeWeighingState), "en{'Change Weighing state'}de{'Wägezustand ändern'}", 999, Description =
                         "Sets the weighing state of all rows marked with the IsSelected checkbox in the weighing list to the state chosen in the target state selection.")]
        public void ChangeWeighingState()
        {
            if (!IsEnabledChangeWeighingState())
                return;

            var weighingsToChange = WeighingList.Where(c => c.IsSelected).ToList();
            foreach (Weighing weighing in weighingsToChange)
            {
                weighing.WeighingState = (WeighingStateEnum)SelectedToWeighingState.Value;
            }

            OnPropertyChanged(nameof(WeighingList));
        }

        public bool IsEnabledChangeWeighingState()
        {
            return
                WeighingList != null
                && WeighingList.Any(c => c.IsSelected)
                && SelectedToWeighingState != null;
        }

        #region Methods -> ACMetod Save

        /// <summary>
        /// Saves this instance.
        /// </summary>
        [ACMethodCommand(gip.core.datamodel.ACClass.ClassName, "en{'Save'}de{'Speichern'}", (short)MISort.Save, false, Global.ACKinds.MSMethodPrePost, Description =
                         "Saves the changed weighing states in the database.")]
        public async void Save()
        {
            if (!PreExecute()) return;
            await OnSave();
            PostExecute();
        }

        public bool IsEnabledSave()
        {
            return OnIsEnabledSave();
        }

        /// <summary>
        /// Undoes the save.
        /// </summary>
        [ACMethodCommand("Partslist", "en{'Undo'}de{'Rückgängig'}", (short)MISort.UndoSave, false, Global.ACKinds.MSMethodPrePost, Description =
                         "Discards unsaved changes of the weighing states.")]
        public void UndoSave()
        {
            if (!PreExecute()) return;
            OnUndoSave();
            PostExecute();
        }

        public bool IsEnabledUndoSave()
        {
            return OnIsEnabledUndoSave();
        }

        #endregion



        #region Methods -> Override
        public override void OnPropertyChanged([CallerMemberName] string name = "")
        {
            base.OnPropertyChanged(name);
            string[] propertiesNKGSearchAgain = new string[]
            {
                nameof(FilterWeighingNo),
                nameof(FilterIdentNr),
                nameof(FilterIdentNr2),
                nameof(FilterStartDate),
                nameof(FilterEndDate),
                nameof(FilterACUrlComponent),
                nameof(FilterACCaption),
                nameof(FilterIsPicking),
                nameof(FilterPickingNo),
                nameof(FilterIsInOrder),
                nameof(FilterInOrderNo),
                 nameof(FilterIsOutOrder),
                nameof(FilterOutOrderNo),
                nameof(FilterIsLabOrder),
                nameof(FilterLabOrderNo),
                nameof(FilterIsVisitorVoucher),
                nameof(FilterVisitorVoucherNo),
                nameof(SelectedFilterWeighingState)
            };

            if (
                    propertiesNKGSearchAgain.Contains(name)

                )
            {
                Search();
            }
        }
        #endregion

        #region Methods -> Navigate

        [ACMethodInteraction("", ConstApp.ShowPicking, 781, true, nameof(SelectedWeighing), Description =
                         "Opens the picking order to which the selected weighing is assigned.")]
        public void NavigateToPicking()
        {
            if (!IsEnabledNavigateToPicking())
                return;

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo();
                info.Entities.Add(new PAOrderInfoEntry(nameof(PickingPos), SelectedWeighing.PickingPosID ?? Guid.Empty));
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledNavigateToPicking()
        {
            if (SelectedWeighing != null && SelectedWeighing.PickingPos != null)
                return true;
            return false;
        }


        [ACMethodInteraction("", ConstApp.ShowInOrder, 781, true, nameof(SelectedWeighing), Description =
                         "Opens the purchase order to which the selected weighing is assigned.")]
        public void NavigateToInOrder()
        {
            if (!IsEnabledNavigateToInOrder())
                return;

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo();
                info.Entities.Add(new PAOrderInfoEntry(nameof(InOrderPos), SelectedWeighing.InOrderPosID ?? Guid.Empty));
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledNavigateToInOrder()
        {
            if (SelectedWeighing != null && SelectedWeighing.InOrderPos != null)
                return true;
            return false;
        }

        [ACMethodInteraction("", ConstApp.ShowOutOrder, 781, true, nameof(SelectedWeighing), Description =
                         "Opens the sales order to which the selected weighing is assigned.")]
        public void NavigateToOutOrder()
        {
            if (!IsEnabledNavigateToOutOrder())
                return;

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo();
                info.Entities.Add(new PAOrderInfoEntry(nameof(OutOrderPos), SelectedWeighing.OutOrderPosID ?? Guid.Empty));
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledNavigateToOutOrder()
        {
            if (SelectedWeighing != null && SelectedWeighing.OutOrderPos != null)
                return true;
            return false;
        }

        [ACMethodInteraction("", ConstApp.ShowLabOrder, 781, true, nameof(SelectedWeighing), Description =
                         "Opens the lab order to which the selected weighing is assigned.")]
        public void NavigateToLabOrder()
        {
            if (!IsEnabledNavigateToLabOrder())
                return;

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo();
                info.Entities.Add(new PAOrderInfoEntry(nameof(LabOrderPos), SelectedWeighing.LabOrderPosID ?? Guid.Empty));
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledNavigateToLabOrder()
        {
            if (SelectedWeighing != null && SelectedWeighing.LabOrderPos != null)
                return true;
            return false;
        }

        [ACMethodInteraction("", ConstApp.ShowVisitorVoucher, 781, true, nameof(SelectedWeighing), Description =
                         "Opens the visitor voucher to which the selected weighing is assigned.")]
        public void NavigateToVisitorVoucher()
        {
            if (!IsEnabledNavigateToVisitorVoucher())
                return;

            PAShowDlgManagerBase service = PAShowDlgManagerBase.GetServiceInstance(this);
            if (service != null)
            {
                PAOrderInfo info = new PAOrderInfo();
                info.Entities.Add(new PAOrderInfoEntry(nameof(VisitorVoucher), SelectedWeighing.VisitorVoucherID ?? Guid.Empty));
                service.ShowDialogOrder(this, info);
            }
        }

        public bool IsEnabledNavigateToVisitorVoucher()
        {
            if (SelectedWeighing != null && SelectedWeighing.VisitorVoucher != null)
                return true;
            return false;
        }

        #endregion


        #endregion

        #region ControlMode
        /// <summary>Called inside the GetControlModes-Method to get the Global.ControlModes from derivations.
        /// This method should be overriden in the derivations to dynmically control the presentation mode depending on the current value which is bound via VBContent</summary>
        /// <param name="vbControl">A WPF-Control that implements IVBContent</param>
        /// <returns>ControlModesInfo</returns>
        public override Global.ControlModes OnGetControlModes(IVBContent vbControl)
        {
            //if (vbControl == null)
            return base.OnGetControlModes(vbControl);

            //return Global.ControlModes.Disabled;
        }
        #endregion

        #region Overrides

        protected override bool HandleExecuteACMethod(out object result, AsyncMethodInvocationMode invocationMode, string acMethodName, core.datamodel.ACClassMethod acClassMethod, params object[] acParameter)
        {
            result = null;
            switch (acMethodName)
            {
                case nameof(ChangeWeighingState):
                    ChangeWeighingState();
                    return true;
                case nameof(IsEnabledChangeWeighingState):
                    result = IsEnabledChangeWeighingState();
                    return true;
                case nameof(IsEnabledLoad):
                    result = IsEnabledLoad();
                    return true;
                case nameof(IsEnabledNavigateToInOrder):
                    result = IsEnabledNavigateToInOrder();
                    return true;
                case nameof(IsEnabledNavigateToLabOrder):
                    result = IsEnabledNavigateToLabOrder();
                    return true;
                case nameof(IsEnabledNavigateToOutOrder):
                    result = IsEnabledNavigateToOutOrder();
                    return true;
                case nameof(IsEnabledNavigateToPicking):
                    result = IsEnabledNavigateToPicking();
                    return true;
                case nameof(IsEnabledNavigateToVisitorVoucher):
                    result = IsEnabledNavigateToVisitorVoucher();
                    return true;
                case nameof(IsEnabledSave):
                    result = IsEnabledSave();
                    return true;
                case nameof(IsEnabledUndoSave):
                    result = IsEnabledUndoSave();
                    return true;
                case nameof(Load):
                    Load(acParameter.Count() == 1 ? (System.Boolean)acParameter[0] : false);
                    return true;
                case nameof(NavigateToInOrder):
                    NavigateToInOrder();
                    return true;
                case nameof(NavigateToLabOrder):
                    NavigateToLabOrder();
                    return true;
                case nameof(NavigateToOutOrder):
                    NavigateToOutOrder();
                    return true;
                case nameof(NavigateToPicking):
                    NavigateToPicking();
                    return true;
                case nameof(NavigateToVisitorVoucher):
                    NavigateToVisitorVoucher();
                    return true;
                case nameof(Save):
                    Save();
                    return true;
                case nameof(Search):
                    Search();
                    return true;
                case nameof(UndoSave):
                    UndoSave();
                    return true;
            }
            return base.HandleExecuteACMethod(out result, invocationMode, acMethodName, acClassMethod, acParameter);
        }

        #endregion


    }
}
