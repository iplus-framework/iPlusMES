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

namespace gip.bso.sales
{
    /// <summary>
    /// Businessobject for managing customer invoices (Invoice) including the call-off of contract lines.
    /// To search invoices enter the search word in the SearchWord property. Additionally the invoice list can be
    /// filtered by invoice number (FilterNo), comment (FilterComment), invoice state (FilterInvoiceState) and by a
    /// material contained in the invoice positions (SelectedFilterMaterial).
    /// The database result is copied to the InvoiceList property.
    /// Then call NavigateFirst() method to set CurrentInvoice with the first record in the list.
    /// CurrentInvoice is used to display and edit the currently selected record; SelectedInvoice holds the selection
    /// of the list and Load() reloads the selected invoice with all positions from the database (for background
    /// changes by other users).
    /// Property changes should always be made to CurrentInvoice and when all field values have been changed, the
    /// Save() method should be called to save the changes in the database before navigating to the next record or
    /// creating a new record. The UndoSave() method discards all unsaved changes.
    /// The New() method creates a new invoice with a new invoice number and assigns the new entity object to the
    /// CurrentInvoice property. The report templates (XMLDesignStart/XMLDesignEnd) are preset with the default
    /// template and the issuer address/person is taken from the user settings. When the billing address with country
    /// is set, the invoice number is regenerated with a country code suffix.
    /// Enter the customer in CurrentInvoice.CustomerCompany, then select the billing address (CurrentBillingCompanyAddress)
    /// and the delivery address (CurrentDeliveryCompanyAddress) from the address lists of the customer.
    /// The Delete() method asks for confirmation (Question50061), deletes all invoice positions and the invoice.
    /// The StornoInvoice() method creates a cancellation (credit note, type 381) for the current invoice and optionally
    /// (Question50123) a corrected reissue invoice (type 384) referencing the original invoice. The storno documents
    /// are created by the overridable CreateStornoInvoices method, so derived business objects can implement a
    /// different cancellation model (e.g. a single negative invoice or a country-specific document type).
    /// The invoice positions are managed with the InvoicePosList property. The NewInvoicePos() method creates a new
    /// position and selects it in CurrentInvoicePos / SelectedInvoicePos. Assign the material, enter the quantity in
    /// TargetQuantityUOM (the unit can be changed via CurrentMDUnit, which converts the quantity) and the price in
    /// PriceNet. Alternatively a price can be taken over from a price list via the SelectedPriceListMaterial property.
    /// The DeleteInvoicePos() method deletes the selected position (a contract call-off is revoked first) and renumbers
    /// the remaining positions. The ChangeTargetQuantity property allows to overwrite the target quantity of the
    /// current position. Positions with sequence below 1000 are data positions (InvoicePosDataList), positions with
    /// negative net price and sequence >= 1000 are discounts (InvoicePosDiscountList).
    /// Contract call-offs: on the contract tab the OpenContractPosList property contains open contract lines
    /// (OutOrderPos of order type Contract, not yet completely assigned). The list can be filtered by material
    /// (FilterMaterial) and delivery date range (FilterDelivDateFrom / FilterDelivDateTo); FilterDialogContractPos()
    /// opens the filter dialog and RefreshOpenContractPosList() re-executes the search. Select a contract line in
    /// SelectedOpenContractPos, optionally enter a PartialQuantity, and call AssignContractPos() to call off the
    /// contract line: a new invoice position with the material and quantity is created (or the quantity is added to
    /// the current position when AssignToCurrentPosition is true) and a child OutOrderPos is created under the
    /// contract line. The UnAssignContractPos() method revokes the call-off of the current invoice position.
    /// Alternative currency: if the invoice currency has alternative exchange rates valid at the invoice date, they are
    /// offered in AlternativeCurrExchList; AssignAlternativeCurrency() opens a dialog to assign one to the invoice
    /// (DialogAssignAlternativeCurrencyOK / DialogAssignAlternativeCurrencyCancel). UpdateExchangeRate() refreshes the
    /// exchange rate of the current invoice.
    /// The issuer (tenant) data is selected via SelectedTenantCompany, SelectedInvoiceCompanyAddress and
    /// SelectedInvoiceCompanyPerson; when an invoice is loaded the issuer of the underlying order is preset
    /// (ResetAccessTenantCompanyFilter).
    /// For printing, BuildInvoicePosData() prepares the position data (InvoiceDataList, InvoiceDiscountList) and the
    /// tax overview (TaxOverviewList); the BSO implements OnPrintingPhase for the report engine.
    /// ShowDialogOrder(invoiceNo) / ShowDialogOrderInfo(paOrderInfo) open the invoice dialog for a specific invoice
    /// (e.g. called from order monitoring); DialogOK() / DialogCancel() close it.
    /// Configuration values: SignWithXAdES, CommonNameCert and CommonNameFilter control the e-invoice signing.
    /// Visit https://github.com/search?q=org%3Aiplus-framework%20BSOInvoice&type=code for more information.
    /// </summary>
    [ACClassInfo(Const.PackName_VarioSales, "en{'Invoice'}de{'Rechnung'}", Global.ACKinds.TACBSO, Global.ACStorableTypes.NotStorable, true, true, Const.QueryPrefix + Invoice.ClassName,
                 Description = @"Businessobject for managing customer invoices (Invoice) including the call-off of contract lines.
                                To search invoices enter the search word in the SearchWord property. Additionally the invoice list can be
                                filtered by invoice number (FilterNo), comment (FilterComment), invoice state (FilterInvoiceState) and by a
                                material contained in the invoice positions (SelectedFilterMaterial).
                                The database result is copied to the InvoiceList property.
                                Then call NavigateFirst() method to set CurrentInvoice with the first record in the list.
                                CurrentInvoice is used to display and edit the currently selected record; SelectedInvoice holds the selection
                                of the list and Load() reloads the selected invoice with all positions from the database (for background
                                changes by other users).
                                Property changes should always be made to CurrentInvoice and when all field values have been changed, the
                                Save() method should be called to save the changes in the database before navigating to the next record or
                                creating a new record. The UndoSave() method discards all unsaved changes.
                                The New() method creates a new invoice with a new invoice number and assigns the new entity object to the
                                CurrentInvoice property. The report templates (XMLDesignStart/XMLDesignEnd) are preset with the default
                                template and the issuer address/person is taken from the user settings. When the billing address with country
                                is set, the invoice number is regenerated with a country code suffix.
                                Enter the customer in CurrentInvoice.CustomerCompany, then select the billing address (CurrentBillingCompanyAddress)
                                and the delivery address (CurrentDeliveryCompanyAddress) from the address lists of the customer.
                                The Delete() method asks for confirmation (Question50061), deletes all invoice positions and the invoice.
                                The StornoInvoice() method creates a cancellation (credit note, type 381) for the current invoice and optionally
                                (Question50123) a corrected reissue invoice (type 384) referencing the original invoice. The storno documents
                                are created by the overridable CreateStornoInvoices method, so derived business objects can implement a
                                different cancellation model (e.g. a single negative invoice or a country-specific document type).
                                The invoice positions are managed with the InvoicePosList property. The NewInvoicePos() method creates a new
                                position and selects it in CurrentInvoicePos / SelectedInvoicePos. Assign the material, enter the quantity in
                                TargetQuantityUOM (the unit can be changed via CurrentMDUnit, which converts the quantity) and the price in
                                PriceNet. Alternatively a price can be taken over from a price list via the SelectedPriceListMaterial property.
                                The DeleteInvoicePos() method deletes the selected position (a contract call-off is revoked first) and renumbers
                                the remaining positions. The ChangeTargetQuantity property allows to overwrite the target quantity of the
                                current position. Positions with sequence below 1000 are data positions (InvoicePosDataList), positions with
                                negative net price and sequence >= 1000 are discounts (InvoicePosDiscountList).
                                Contract call-offs: on the contract tab the OpenContractPosList property contains open contract lines
                                (OutOrderPos of order type Contract, not yet completely assigned). The list can be filtered by material
                                (FilterMaterial) and delivery date range (FilterDelivDateFrom / FilterDelivDateTo); FilterDialogContractPos()
                                opens the filter dialog and RefreshOpenContractPosList() re-executes the search. Select a contract line in
                                SelectedOpenContractPos, optionally enter a PartialQuantity, and call AssignContractPos() to call off the
                                contract line: a new invoice position with the material and quantity is created (or the quantity is added to
                                the current position when AssignToCurrentPosition is true) and a child OutOrderPos is created under the
                                contract line. The UnAssignContractPos() method revokes the call-off of the current invoice position.
                                Alternative currency: if the invoice currency has alternative exchange rates valid at the invoice date, they are
                                offered in AlternativeCurrExchList; AssignAlternativeCurrency() opens a dialog to assign one to the invoice
                                (DialogAssignAlternativeCurrencyOK / DialogAssignAlternativeCurrencyCancel). UpdateExchangeRate() refreshes the
                                exchange rate of the current invoice.
                                The issuer (tenant) data is selected via SelectedTenantCompany, SelectedInvoiceCompanyAddress and
                                SelectedInvoiceCompanyPerson; when an invoice is loaded the issuer of the underlying order is preset
                                (ResetAccessTenantCompanyFilter).
                                For printing, BuildInvoicePosData() prepares the position data (InvoiceDataList, InvoiceDiscountList) and the
                                tax overview (TaxOverviewList); the BSO implements OnPrintingPhase for the report engine.
                                ShowDialogOrder(invoiceNo) / ShowDialogOrderInfo(paOrderInfo) open the invoice dialog for a specific invoice
                                (e.g. called from order monitoring); DialogOK() / DialogCancel() close it.
                                Configuration values: SignWithXAdES, CommonNameCert and CommonNameFilter control the e-invoice signing.
                                Visit https://github.com/search?q=org%3Aiplus-framework%20BSOInvoice&type=code for more information.")]
    public class BSOInvoice : ACBSOvbNav, IOutOrderPosBSO
    {

        #region private
        private UserSettings CurrentUserSettings { get; set; }

        #endregion

        #region c´tors

        public BSOInvoice(gip.core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
            : base(acType, content, parentACObject, parameter, acIdentifier)
        {
        }

        public override bool ACInit(Global.ACStartTypes startChildMode = Global.ACStartTypes.Automatic)
        {
            if (!base.ACInit(startChildMode))
                return false;
            TempReportData = new ReportData();

            _OutDeliveryNoteManager = ACOutDeliveryNoteManager.ACRefToServiceInstance(this);
            if (_OutDeliveryNoteManager == null)
                throw new Exception("OutDeliveryNoteManager not configured");

            _SignWithXAdES = new ACPropertyConfigValue<bool>(this, nameof(SignWithXAdES), false);
            _CommonNameCert = new ACPropertyConfigValue<string>(this, nameof(CommonNameCert), "iPlus-MES Invoice");
            _CommonNameFilter = new ACPropertyConfigValue<string>(this, nameof(CommonNameFilter), "");

            CurrentUserSettings = DatabaseApp.UserSettings.Where(c => c.VBUserID == Root.Environment.User.VBUserID).FirstOrDefault();

            Search();
            SetSelectedPos();

            //const string C_Issuer = "iPlus-MES Invoice";

            return true;
        }

        public override async Task<bool> ACDeInit(bool deleteACClassTask = false)
        {
            if (_OutDeliveryNoteManager != null)
            {
                ACOutDeliveryNoteManager.DetachACRefFromServiceInstance(this, _OutDeliveryNoteManager);
                _OutDeliveryNoteManager = null;
            }

            this._CurrentMDUnit = null;
            this._CurrentInvoicePos = null;
            this._SelectedInvoicePos = null;
            this._UnSavedUnAssignedContractPos = null;
            this._PartialQuantity = null;
            _SelectedFilterMaterial = null;

            if (_AccessPrimary != null)
                _AccessPrimary.NavSearchExecuting -= _AccessPrimary_NavSearchExecuting;

            bool result = await base.ACDeInit(deleteACClassTask);

            if (_AccessInvoicePos != null)
            {
                await _AccessInvoicePos.ACDeInit(false);
                _AccessInvoicePos = null;
            }
            if (_AccessPrimary != null)
            {
                await _AccessPrimary.ACDeInit(false);
                _AccessPrimary = null;
            }
            if (_AccessOpenContractPos != null)
            {
                await _AccessOpenContractPos.ACDeInit(false);
                _AccessOpenContractPos = null;
            }
            if (_AccessFilterMaterial != null)
            {
                await _AccessFilterMaterial.ACDeInit(false);
                _AccessFilterMaterial = null;
            }

            return result;

        }

        #endregion

        #region configuration
        private ACPropertyConfigValue<bool> _SignWithXAdES;
        [ACPropertyConfig("en{'Sign with XAdES'}de{'Mit XAdES signieren'}", Description = "Configuration value: enables XAdES signing of (e-)invoices.")]
        public bool SignWithXAdES
        {
            get
            {
                return _SignWithXAdES.ValueT;
            }
            set
            {
                _SignWithXAdES.ValueT = value;
            }
        }

        private ACPropertyConfigValue<string> _CommonNameCert;
        [ACPropertyConfig("en{'Common name for signing'}de{'Common-Name zum Unterschreiben'}", Description = "Configuration value: common name (CN) of the certificate used for signing. Default: iPlus-MES Invoice.")]
        public string CommonNameCert
        {
            get
            {
                return _CommonNameCert.ValueT;
            }
            set
            {
                _CommonNameCert.ValueT = value;
            }
        }

        private ACPropertyConfigValue<string> _CommonNameFilter;
        [ACPropertyConfig("en{'Common name for filtering'}de{'Common-Name zum filtern'}", Description = "Configuration value: filter for the certificate common name when selecting a signing certificate.")]
        public string CommonNameFilter
        {
            get
            {
                return _CommonNameFilter.ValueT;
            }
            set
            {
                _CommonNameFilter.ValueT = value;
            }
        }

        #endregion

        #region Filters

        #region Properties - > FilterMaterial

        ACAccess<Material> _AccessFilterMaterial;
        [ACPropertyAccess(9999, "FilterMaterial", Description = "Access for the material filter of the invoice search. The result is offered in FilterMaterialList.")]
        public ACAccess<Material> AccessFilterMaterial
        {
            get
            {
                if (_AccessFilterMaterial == null && ACType != null)
                {
                    ACQueryDefinition acQueryDefinition = Root.Queries.CreateQuery(null, Const.QueryPrefix + Material.ClassName, ACType.ACIdentifier);
                    acQueryDefinition.TakeCount = 2000;
                    acQueryDefinition.ClearFilter();
                    _AccessFilterMaterial = acQueryDefinition.NewAccess<Material>("FilterMaterial", this);
                    BuildInOrderMaterialFilterColumns(_AccessFilterMaterial.NavACQueryDefinition);
                    _AccessFilterMaterial.NavSearch();
                }
                return _AccessFilterMaterial;
            }
        }

        private List<string> materialGroups;

        public virtual void BuildInOrderMaterialFilterColumns(ACQueryDefinition acQueryDefinition)
        {
            if (materialGroups == null)
                materialGroups = DatabaseApp.InOrderPos.Select(c => c.Material.MDMaterialGroup.MDKey).Distinct().OrderBy(c => c).ToList();
            string filterPropertyName = @"MDMaterialGroup\MDKey";
            if (!acQueryDefinition.ACFilterColumns.Any(c => c.PropertyName == filterPropertyName))
            {
                acQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.parenthesisOpen, null, Global.LogicalOperators.none, Global.Operators.and, null, true));
                foreach (var materialGroupName in materialGroups)
                {
                    acQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.filter, filterPropertyName, Global.LogicalOperators.equal, Global.Operators.or, materialGroupName, true));
                }
                acQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.parenthesisClose, null, Global.LogicalOperators.none, Global.Operators.and, null, true));
            }
        }

        [ACPropertyInfo(9999, "FilterMaterial", Description = "List of materials for the invoice search filter (restricted to material groups used in customer orders).")]
        public IEnumerable<Material> FilterMaterialList
        {
            get
            {
                return AccessFilterMaterial.NavList;
            }
        }

        private Material _SelectedFilterMaterial;
        [ACPropertySelected(9999, "FilterMaterial", "en{'Material'}de{'Material'}", Description = "Material filter for the invoice search: only invoices containing this material in a position are listed.")]
        public Material SelectedFilterMaterial
        {
            get
            {
                return _SelectedFilterMaterial;
            }
            set
            {
                if (_SelectedFilterMaterial != value)
                {
                    _SelectedFilterMaterial = value;
                    OnPropertyChanged("SelectedFilterMaterial");
                }
            }
        }

        #endregion

        #region Properties -> FilterOrderState

        public gip.mes.datamodel.MDInvoiceState.InvoiceStates? FilterInvoiceState
        {
            get
            {
                if (SelectedFilterInvoiceState == null) return null;
                return (gip.mes.datamodel.MDInvoiceState.InvoiceStates)Enum.Parse(typeof(gip.mes.datamodel.MDInvoiceState.InvoiceStates), SelectedFilterInvoiceState.Value.ToString());
            }
        }


        private ACValueItem _SelectedFilterInvoiceState;
        [ACPropertySelected(9999, "FilterInvoiceState", "en{'Invoice state'}de{'Rechnungsstatus'}", Description = "Invoice state filter for the invoice search.")]
        public ACValueItem SelectedFilterInvoiceState
        {
            get
            {
                return _SelectedFilterInvoiceState;
            }
            set
            {
                if (_SelectedFilterInvoiceState != value)
                {
                    _SelectedFilterInvoiceState = value;
                    OnPropertyChanged("SelectedFilterInvoiceState");
                }
            }
        }


        private ACValueItemList _FilterInvoiceStateList;
        [ACPropertyList(9999, "FilterInvoiceState", Description = "List of invoice states offered in the state filter.")]
        public ACValueItemList FilterInvoiceStateList
        {
            get
            {
                if (_FilterInvoiceStateList == null)
                {
                    _FilterInvoiceStateList = new ACValueItemList("InvoiceStatesList");
                    _FilterInvoiceStateList.AddRange(DatabaseApp.MDInvoiceState.ToList().Select(x => new ACValueItem(x.MDInvoiceStateName, x.InvoiceStateIndex, null)).ToList());
                }
                return _FilterInvoiceStateList;
            }
        }

        [ACPropertyInfo(300, nameof(FilterNo), "en{'Invoice No.'}de{'Rechnungs Nr.'}", Description = "Search value for the invoice number (contains filter) of the invoice list.")]
        public string FilterNo
        {
            get
            {
                return AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(Invoice.NoColumnName);
            }
            set
            {
                string tmp = AccessPrimary.NavACQueryDefinition.GetSearchValue<string>(Invoice.NoColumnName);
                if (tmp != value)
                {
                    AccessPrimary.NavACQueryDefinition.SetSearchValue<string>(Invoice.NoColumnName, value);
                    OnPropertyChanged();
                }
            }
        }


        [ACPropertyInfo(301, nameof(FilterComment), ConstApp.Comment, Description = "Search value for the comment of the invoice list.")]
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

        #region ControlMode
        public override Global.ControlModes OnGetControlModes(IVBContent vbControl)
        {
            //CurrentInvoice.MDCurrencyExchange
            if (vbControl == null)
                return base.OnGetControlModes(vbControl);

            Global.ControlModes result = base.OnGetControlModes(vbControl);
            if (result < Global.ControlModes.Enabled)
                return result;
            if (!String.IsNullOrEmpty(vbControl.VBContent))
            {
                if (vbControl.VBContent.StartsWith("CurrentInvoice\\MDCurrencyExchange"))
                {
                    if (CurrentInvoice == null || !CurrentInvoice.IsExchangeRateValid)
                        return Global.ControlModes.EnabledWrong;
                    else
                        return Global.ControlModes.Disabled;
                }
            }
            //switch (vbControl.VBContent)
            //{
            //    case "CurrentInvoice\\MDCurrencyExchange":
            //        {
            //            if (CurrentInvoice == null || !CurrentInvoice.IsExchangeRateValid)
            //                return Global.ControlModes.EnabledWrong;
            //            break;
            //        }
            //}

            return result;
        }
        #endregion

        #region Managers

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

        #endregion

        #region BSO->ACProperty

        #region 1. Invoice
        public override IAccessNav AccessNav { get { return AccessPrimary; } }
        ACAccessNav<Invoice> _AccessPrimary;
        [ACPropertyAccessPrimary(100, Invoice.ClassName, Description = "Primary navigation access to the Invoice entities. The search result is available as InvoiceList, the selection as SelectedInvoice and the current record as CurrentInvoice. Default sort: InvoiceDate descending.")]
        public ACAccessNav<Invoice> AccessPrimary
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
                    _AccessPrimary = navACQueryDefinition.NewAccessNav<Invoice>(Invoice.ClassName, this);
                    _AccessPrimary.NavSearchExecuting += _AccessPrimary_NavSearchExecuting;
                }
                return _AccessPrimary;
            }
        }

        private IQueryable<Invoice> _AccessPrimary_NavSearchExecuting(IQueryable<Invoice> result)
        {
            IQueryable<Invoice> query = result as IQueryable<Invoice>;
            if (query != null)
            {
                query.Include(c => c.CustomerCompany)
                     .Include(c => c.DeliveryCompanyAddress)
                     .Include(c => c.BillingCompanyAddress)
                     .Include(c => c.OutOrder)
                     .Include(c => c.IssuerCompanyAddress)
                     .Include(c => c.IssuerCompanyPerson);
            }
            if (SelectedFilterMaterial != null)
                result = result.Where(c => c.InvoicePos_Invoice.Any(mt => mt.MaterialID == SelectedFilterMaterial.MaterialID));
            if (FilterInvoiceState.HasValue)
                result = result.Where(x => x.MDInvoiceState.InvoiceStateIndex == (short)FilterInvoiceState.Value);
            return result;
        }

        public List<ACFilterItem> NavigationqueryDefaultFilter
        {
            get
            {
                List<ACFilterItem> aCFilterItems = new List<ACFilterItem>();
                aCFilterItems.Add(new ACFilterItem(Global.FilterTypes.filter, "InvoiceNo", Global.LogicalOperators.contains, Global.Operators.and, null, true, true));
                aCFilterItems.Add(new ACFilterItem(Global.FilterTypes.filter, "Comment", Global.LogicalOperators.contains, Global.Operators.and, "", false, false));
                return aCFilterItems;
            }
        }

        private List<ACSortItem> NavigationqueryDefaultSort
        {
            get
            {
                List<ACSortItem> acSortItems = new List<ACSortItem>();

                ACSortItem acSortInvoiceDate = new ACSortItem("InvoiceDate", core.datamodel.Global.SortDirections.descending, true);
                acSortItems.Add(acSortInvoiceDate);

                return acSortItems;
            }
        }


        [ACPropertyCurrent(101, Invoice.ClassName, Description = "Currently edited invoice. Change the invoice data on this entity (customer, addresses, dates, state, comment, ...) and call Save() to persist.")]
        public Invoice CurrentInvoice
        {
            get
            {
                if (AccessPrimary == null)
                    return null;
                return AccessPrimary.Current;
            }
            set
            {
                if (CurrentInvoice != null)
                {
                    CurrentInvoice.PropertyChanged -= CurrentInvoice_PropertyChanged;
                    if (string.IsNullOrEmpty(CurrentInvoice.XMLDesignStart))
                        CurrentInvoice.XMLDesignStart = OutDeliveryNoteManager.GetDefaultTemplate();
                    if (string.IsNullOrEmpty(CurrentInvoice.XMLDesignEnd))
                        CurrentInvoice.XMLDesignEnd = OutDeliveryNoteManager.GetDefaultTemplate();
                }

                if (AccessPrimary == null)
                    return;
                if (AccessPrimary.Current != value)
                {
                    AccessPrimary.Current = value;

                    if (CurrentInvoice != null)
                        CurrentInvoice.PropertyChanged += new System.ComponentModel.PropertyChangedEventHandler(CurrentInvoice_PropertyChanged);

                    _AlternativeCurrExchList = null;
                    _SelectedAlternativeCurrExch = null;
                    OnPropertyChanged(nameof(CurrentInvoice));
                    OnPropertyChanged(nameof(InvoicePosList));
                    OnPropertyChanged(nameof(CompanyList));
                    OnPropertyChanged(nameof(BillingCompanyAddressList));
                    OnPropertyChanged(nameof(DeliveryCompanyAddressList));
                    OnPropertyChanged(nameof(CurrentBillingCompanyAddress));
                    OnPropertyChanged(nameof(CurrentDeliveryCompanyAddress));
                    OnPropertyChanged(nameof(AlternativeCurrExchList));
                    OnPropertyChanged(nameof(CurrentReferenceInvoice));

                    SetSelectedPos();

                    ResetAccessTenantCompanyFilter(value);
                }

            }
        }

        public void SetSelectedPos()
        {
            InvoicePos pos = null;
            if (CurrentInvoice != null)
                pos = CurrentInvoice.InvoicePos_Invoice.OrderBy(c => c.Sequence).FirstOrDefault();
            CurrentInvoicePos = pos;
            SelectedInvoicePos = pos;
        }

        void CurrentInvoice_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (OutDeliveryNoteManager != null)
                OutDeliveryNoteManager.HandleIOrderPropertyChange(e.PropertyName, CurrentInvoice);

            switch (e.PropertyName)
            {
                case nameof(Invoice.CustomerCompanyID):

                    OnPropertyChanged(nameof(BillingCompanyAddressList));
                    OnPropertyChanged(nameof(DeliveryCompanyAddressList));
                    OnPropertyChanged(nameof(CurrentBillingCompanyAddress));
                    OnPropertyChanged(nameof(CurrentDeliveryCompanyAddress));
                    OnPropertyChanged(nameof(CurrentReferenceInvoice));

                    break;
                case nameof(Invoice.IssuerCompanyAddressID):
                    if (CurrentInvoice.EntityState == EntityState.Added
                       && CurrentInvoice.BillingCompanyAddress != null
                       && CurrentInvoice.BillingCompanyAddress.MDCountry != null
                       && !string.IsNullOrEmpty(CurrentInvoice.BillingCompanyAddress.MDCountry.MDKey))
                    {
                        string countryCode = "-" + CurrentInvoice.BillingCompanyAddress.MDCountry.MDKey;
                        string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(Invoice), Invoice.NoColumnName, Invoice.FormatNewNo + countryCode, this);
                        CurrentInvoice.InvoiceNo = secondaryKey;
                    }
                    break;
            }
        }

        [ACPropertyList(103, Invoice.ClassName, Description = "Result list of the invoice search. Filled by Search() / NavigateFirst().")]
        public IEnumerable<Invoice> InvoiceList
        {
            get
            {
                return AccessPrimary.NavList;
            }
        }

        [ACPropertySelected(102, Invoice.ClassName, Description = "Currently selected invoice in the search list. Use Load() to reload it from the database.")]
        public Invoice SelectedInvoice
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
                OnPropertyChanged("SelectedInvoice");
            }
        }

        #endregion

        #region 1.1 InvoicePos
        ACAccess<InvoicePos> _AccessInvoicePos;
        [ACPropertyAccess(200, InvoicePos.ClassName, Description = "Access to the invoice positions of the current invoice.")]
        public ACAccess<InvoicePos> AccessInvoicePos
        {
            get
            {
                if (_AccessInvoicePos == null && ACType != null)
                {
                    ACQueryDefinition acQueryDefinition = AccessPrimary.NavACQueryDefinition.ACUrlCommand(Const.QueryPrefix + InvoicePos.ClassName) as ACQueryDefinition;
                    _AccessInvoicePos = acQueryDefinition.NewAccess<InvoicePos>(InvoicePos.ClassName, this);
                }
                return _AccessInvoicePos;
            }
        }

        InvoicePos _CurrentInvoicePos;
        [ACPropertyCurrent(201, InvoicePos.ClassName, Description = "Currently edited invoice position. Change material, quantity (TargetQuantityUOM), unit, price (PriceNet) and comment on this entity and call Save().")]
        public InvoicePos CurrentInvoicePos
        {
            get
            {
                return _CurrentInvoicePos;
            }
            set
            {
                if (_CurrentInvoicePos != value)
                {
                    if (_CurrentInvoicePos != null)
                    {
                        _CurrentInvoicePos.PropertyChanged -= CurrentInvoicePos_PropertyChanged;
                        if (string.IsNullOrEmpty(CurrentInvoicePos.XMLDesign))
                            CurrentInvoicePos.XMLDesign = OutDeliveryNoteManager.GetDefaultTemplate();
                    }

                    _CurrentInvoicePos = value;
                    if (_CurrentInvoicePos != null)
                        _CurrentInvoicePos.PropertyChanged += CurrentInvoicePos_PropertyChanged;
                    CurrentMDUnit = CurrentInvoicePos?.MDUnit;
                    OnPropertyChanged("CurrentInvoicePos");
                    OnPropertyChanged("MDUnitList");
                    OnPropertyChanged("AvailableCompMaterialList");
                }
            }
        }

        void CurrentInvoicePos_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (OutDeliveryNoteManager != null)
                OutDeliveryNoteManager.HandleIOrderPosPropertyChange(DatabaseApp, this, e.PropertyName,
                    CurrentInvoice, CurrentInvoicePos, CurrentInvoice.InvoicePos_Invoice.Select(c => (IOutOrderPos)c).ToList(), CurrentInvoice?.BillingCompanyAddress);
        }

        public void OnPricePropertyChanged()
        {
            if (CurrentInvoice != null)
            {
                CurrentInvoice.OnPricePropertyChanged();
            }
        }

        /// <summary>
        /// Recalculates the header totals (PriceNet, PriceGross) and the tax overview of the current
        /// invoice from its current positions. Must be called whenever positions are added or removed
        /// directly (without a position property-change notification), so that the persisted header
        /// totals always match the sum of the positions.
        /// </summary>
        protected void RecalculateInvoiceTotals()
        {
            if (CurrentInvoice == null || OutDeliveryNoteManager == null)
                return;

            OnPricePropertyChanged();
            OutDeliveryNoteManager.CalculateTaxOverview(this, CurrentInvoice,
                CurrentInvoice.InvoicePos_Invoice.Where(c => c.EntityState != EntityState.Deleted)
                    .Select(c => (IOutOrderPos)c).ToList());
            OnPropertyChanged(nameof(TaxOverviewList));
        }

        [ACPropertyList(203, InvoicePos.ClassName, Description = "All positions of the current invoice ordered by sequence.")]
        public IEnumerable<InvoicePos> InvoicePosList
        {
            get
            {
                if (CurrentInvoice == null)
                    return null;
                return CurrentInvoice.InvoicePos_Invoice.Where(c => c.EntityState != EntityState.Deleted).OrderBy(c => c.Sequence);
            }
        }

        InvoicePos _SelectedInvoicePos;
        [ACPropertySelected(202, InvoicePos.ClassName, Description = "Currently selected invoice position in the position list.")]
        public InvoicePos SelectedInvoicePos
        {
            get
            {
                return _SelectedInvoicePos;
            }
            set
            {
                _SelectedInvoicePos = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Gets the MU quantity unit list.
        /// </summary>
        /// <value>The MU quantity unit list.</value>
        [ACPropertyList(205, MDUnit.ClassName, Description = "Units available for the material of the current invoice position.")]
        public IEnumerable<MDUnit> MDUnitList
        {
            get
            {
                if (CurrentInvoicePos == null || CurrentInvoicePos.Material == null)
                    return null;
                return CurrentInvoicePos.Material.MDUnitList;
            }
        }

        #region Property -> InvoicePos -> MDUnit

        MDUnit _CurrentMDUnit;
        /// <summary>
        /// Gets or sets the current MU quantity unit.
        /// </summary>
        /// <value>The current MU quantity unit.</value>
        [ACPropertyCurrent(206, MDUnit.ClassName, "en{'New Unit'}de{'Neue Einheit'}", Description = "Unit of the current invoice position. Setting it converts the target quantity to the new unit.")]
        public MDUnit CurrentMDUnit
        {
            get
            {
                return _CurrentMDUnit;
            }
            set
            {
                _CurrentMDUnit = value;
                if (CurrentInvoicePos != null && CurrentInvoicePos.MDUnit != value)
                {
                    CurrentInvoicePos.MDUnit = value;
                    if (CurrentInvoicePos.MDUnit != null)
                        CurrentInvoicePos.TargetQuantity = CurrentInvoicePos.Material.ConvertQuantity(CurrentInvoicePos.TargetQuantityUOM, CurrentInvoicePos.Material.BaseMDUnit, CurrentInvoicePos.MDUnit);
                    OnPropertyChanged("CurrentInvoicePos");
                }
                OnPropertyChanged("CurrentMDUnit");
            }
        }

        #endregion

        #region Alternative Currency
        MDCurrencyExchange _SelectedAlternativeCurrExch;
        [ACPropertySelected(211, "MDCurrencyExchange", "en{'Alternative Currency'}de{'Alternative Währung'}", Description = "Selected alternative exchange rate in the AssignAlternativeCurrency dialog. Assigned to the invoice with DialogAssignAlternativeCurrencyOK().")]
        public MDCurrencyExchange SelectedAlternativeCurrExch
        {
            get
            {
                return _SelectedAlternativeCurrExch;
            }
            set
            {
                _SelectedAlternativeCurrExch = value;
            }
        }
        List<MDCurrencyExchange> _AlternativeCurrExchList;
        [ACPropertyList(210, "MDCurrencyExchange", Description = "Alternative exchange rates of the invoice currency valid at the invoice date.")]
        public IEnumerable<MDCurrencyExchange> AlternativeCurrExchList
        {
            get
            {
                if (_AlternativeCurrExchList != null)
                    return _AlternativeCurrExchList;
                _AlternativeCurrExchList = CurrentInvoice?.MDCurrency?.GetAlternativeExchangeRates(CurrentInvoice.InvoiceDate).ToList();
                return _AlternativeCurrExchList;
            }
        }
        #endregion

        Nullable<double> _ChangeTargetQuantity = null;
        [ACPropertyInfo(608, "", "en{'New Target Quantity'}de{'Neue Sollmenge'}", Description = "Input field to overwrite the target quantity of the current invoice position (applied immediately when greater than zero).")]
        public Nullable<double> ChangeTargetQuantity
        {
            get
            {
                return _ChangeTargetQuantity;
            }
            set
            {
                _ChangeTargetQuantity = value;
                if (_ChangeTargetQuantity.HasValue && (_ChangeTargetQuantity.Value > 0) && CurrentInvoicePos != null && CurrentInvoicePos.Material != null)
                {
                    CurrentInvoicePos.TargetQuantity = _ChangeTargetQuantity.Value;
                }
                _ChangeTargetQuantity = null;
                OnPropertyChanged("ChangeTargetQuantity");
            }
        }

        #endregion

        #region 1.2 Pos extended

        #region 1.2 Pos extended -> InvoicePosData
        private InvoicePos _SelectedInvoicePosData;
        /// <summary>
        /// Selected property for InvoicePos
        /// </summary>
        /// <value>The selected InvoicePosData</value>
        [ACPropertySelected(9999, "InvoicePosData", "en{'Position'}de{'Position'}", Description = "Selected position in the invoice data (report) view.")]
        public InvoicePos SelectedInvoicePosData
        {
            get
            {
                return _SelectedInvoicePosData;
            }
            set
            {
                if (_SelectedInvoicePosData != value)
                {
                    _SelectedInvoicePosData = value;
                    OnPropertyChanged("SelectedInvoicePosData");
                }
            }
        }


        /// <summary>
        /// List property for InvoicePos
        /// </summary>
        /// <value>The InvoicePosData list</value>
        [ACPropertyList(9999, "InvoicePosData", Description = "Data positions of the current invoice (sequence below 1000) used for the printout.")]
        public List<InvoicePos> InvoicePosDataList
        {
            get
            {
                if (InvoicePosList == null)
                    return null;
                return InvoicePosList.Where(c => c.Sequence < 1000).OrderBy(c => c.Sequence).ToList();
            }
        }

        #endregion

        #region 1.2 Pos extended -> InvoicePosDiscount
        private InvoicePos _SelectedInvoicePosDiscount;
        /// <summary>
        /// Selected property for InvoicePos
        /// </summary>
        /// <value>The selected InvoicePosDiscount</value>
        [ACPropertySelected(9999, "InvoicePosDiscount", "en{'Discount'}de{'Rabatt'}", Description = "Selected discount position in the discount (report) view.")]
        public InvoicePos SelectedInvoicePosDiscount
        {
            get
            {
                return _SelectedInvoicePosDiscount;
            }
            set
            {
                if (_SelectedInvoicePosDiscount != value)
                {
                    _SelectedInvoicePosDiscount = value;
                    OnPropertyChanged("SelectedInvoicePosDiscount");
                }
            }
        }


        /// <summary>
        /// List property for InvoicePos
        /// </summary>
        /// <value>The InvoicePosDiscount list</value>
        [ACPropertyList(9999, "InvoicePosDiscount", Description = "Discount positions of the current invoice (net price below zero and sequence >= 1000) used for the printout.")]
        public List<InvoicePos> InvoicePosDiscountList
        {
            get
            {
                if (InvoicePosList == null)
                    return null;
                return InvoicePosList.Where(c => c.PriceNet < 0 && c.Sequence >= 1000).OrderBy(c => c.Sequence).ToList();
            }
        }

        #endregion


        #region Company
        /// <summary>
        /// Liste aller Unternehmen, die Lieferanten sind
        /// </summary>
        [ACPropertyList(300, Company.ClassName, Description = "List of all companies flagged as customers, for the customer selection of the invoice.")]
        public IEnumerable<Company> CompanyList
        {
            get
            {
                return DatabaseApp.Company
                    .Where(c => c.IsCustomer)
                    .OrderBy(c => c.CompanyName);
            }
        }

        [ACPropertyList(301, "BillingCompanyAddress", Description = "Billing addresses of the invoice customer.")]
        public IEnumerable<CompanyAddress> BillingCompanyAddressList
        {
            get
            {
                if (CurrentInvoice == null || CurrentInvoice.CustomerCompany == null)
                    return null;
                if (!CurrentInvoice.CustomerCompany.CompanyAddress_Company_IsLoaded)
                    CurrentInvoice.CustomerCompany.CompanyAddress_Company.AutoLoad(CurrentInvoice.CustomerCompany.CompanyAddress_CompanyReference, CurrentInvoice);
                return CurrentInvoice.CustomerCompany.CompanyAddress_Company
                    .Where(c => c.IsBillingCompanyAddress)
                    .OrderBy(c => c.Name1);
            }
        }

        [ACPropertyList(302, "DeliveryCompanyAddress", Description = "Delivery addresses of the invoice customer.")]
        public IEnumerable<CompanyAddress> DeliveryCompanyAddressList
        {
            get
            {
                if (CurrentInvoice == null || CurrentInvoice.CustomerCompany == null)
                    return null;
                if (!CurrentInvoice.CustomerCompany.CompanyAddress_Company_IsLoaded)
                    CurrentInvoice.CustomerCompany.CompanyAddress_Company.AutoLoad(CurrentInvoice.CustomerCompany.CompanyAddress_CompanyReference, CurrentInvoice);
                return CurrentInvoice.CustomerCompany.CompanyAddress_Company
                    .Where(c => c.IsDeliveryCompanyAddress)
                    .OrderBy(c => c.Name1);
            }
        }

        [ACPropertyCurrent(303, "BillingCompanyAddress", ConstApp.BillingCompanyAddress, Description = "Billing address of the current invoice. Changing it may regenerate the invoice number with a country code suffix.")]
        public CompanyAddress CurrentBillingCompanyAddress
        {
            get
            {
                if (CurrentInvoice == null)
                    return null;
                return CurrentInvoice.BillingCompanyAddress;
            }
            set
            {
                if (CurrentInvoice != null && value != null)
                {
                    CurrentInvoice.BillingCompanyAddress = value;
                    OnPropertyChanged();
                }
            }
        }

        [ACPropertyCurrent(304, "DeliveryCompanyAddress", ConstApp.DeliveryCompanyAddress, Description = "Delivery address of the current invoice.")]
        public CompanyAddress CurrentDeliveryCompanyAddress
        {
            get
            {
                if (CurrentInvoice == null)
                    return null;
                return CurrentInvoice.DeliveryCompanyAddress;
            }
            set
            {
                if (CurrentInvoice != null && value != null)
                {
                    CurrentInvoice.DeliveryCompanyAddress = value;
                    OnPropertyChanged();
                }
            }
        }

        public const string ReferenceInvoice = "ReferenceInvoice";

        [ACPropertyCurrent(307, nameof(ReferenceInvoice), "en{'Reference Invoice'}de{'Referenzrechnung'}", Description = "Reference invoice of the current invoice (e.g. for corrections/storno).")]
        public Invoice CurrentReferenceInvoice
        {
            get
            {
                if (CurrentInvoice == null)
                    return null;
                return CurrentInvoice.Invoice1_ReferenceInvoice;
            }
            set
            {
                if (CurrentInvoice != null)
                {
                    CurrentInvoice.Invoice1_ReferenceInvoice = value;
                    CurrentInvoice.OnEntityPropertyChanged(nameof(Invoice.Invoice1_ReferenceInvoice));
                    OnPropertyChanged();
                }
            }
        }

        [ACPropertyList(308, nameof(ReferenceInvoice), Description = "All other invoices offered as reference invoice, ordered by invoice date descending.")]
        public IEnumerable<Invoice> ReferenceInvoiceList
        {
            get
            {
                Guid? currentInvoiceID = null;
                if (CurrentInvoice != null)
                {
                    currentInvoiceID = CurrentInvoice.InvoiceID;
                }
                return
                    DatabaseApp
                    .Invoice
                    .Where(c => currentInvoiceID == null || c.InvoiceID != currentInvoiceID)
                    .OrderByDescending(c => c.InvoiceDate)
                    .ToArray();
            }
        }

        #endregion

        #region 1.2 OpenContractPos
        /// <summary>
        /// The _ access delivery note pos
        /// </summary>
        ACAccessNav<OutOrderPos> _AccessOpenContractPos;
        /// <summary>
        /// Gets the access delivery note pos.
        /// </summary>
        /// <value>The access delivery note pos.</value>
        [ACPropertyAccess(400, "OpenContractPos", Description = "Navigation access to open contract lines (OutOrderPos of order type Contract, not completely assigned) for the contract call-off.")]
        public ACAccessNav<OutOrderPos> AccessOpenContractPos
        {
            get
            {
                if (_AccessOpenContractPos == null && ACType != null)
                {
                    ACQueryDefinition acQueryDef = Root.Queries.CreateQuery(null, Const.QueryPrefix + "OutOpenContractPos", ACType.ACIdentifier);
                    if (acQueryDef != null)
                    {
                        acQueryDef.CheckAndReplaceColumnsIfDifferent(OpenContractPosDefaultFilter, OpenContractPosDefaultSort, true, true);
                    }

                    _AccessOpenContractPos = acQueryDef.NewAccessNav<OutOrderPos>(OutOrderPos.ClassName, this);
                    _AccessOpenContractPos.AutoSaveOnNavigation = false;
                    _AccessOpenContractPos.NavSearch(DatabaseApp);
                }
                return _AccessOpenContractPos;
            }
        }

        protected virtual List<ACFilterItem> OpenContractPosDefaultFilter
        {
            get
            {
                return new List<ACFilterItem>()
                {
                    new ACFilterItem(Global.FilterTypes.filter, "MDDelivPosState\\MDDelivPosStateIndex", Global.LogicalOperators.lessThan, Global.Operators.and, ((short) MDDelivPosState.DelivPosStates.CompletelyAssigned).ToString(), true),
                    new ACFilterItem(Global.FilterTypes.filter, "OutOrderPos1_ParentOutOrderPos", Global.LogicalOperators.isNull, Global.Operators.and, "", true),
                    new ACFilterItem(Global.FilterTypes.filter, OutOrder.ClassName + "\\" + MDOutOrderType.ClassName + "\\OrderTypeIndex", Global.LogicalOperators.equal, Global.Operators.and, ((short) GlobalApp.OrderTypes.Contract).ToString(), true),
                    new ACFilterItem(Global.FilterTypes.filter, _CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual, Global.Operators.and, "", true),
                    new ACFilterItem(Global.FilterTypes.filter, _CTargetDeliveryMaxDateProperty, Global.LogicalOperators.lessThanOrEqual, Global.Operators.and, "", true),
                    new ACFilterItem(Global.FilterTypes.parenthesisOpen, null, Global.LogicalOperators.none, Global.Operators.and, null, true),
                    new ACFilterItem(Global.FilterTypes.filter, _CMaterialNoProperty, Global.LogicalOperators.contains, Global.Operators.or, "", true),
                    new ACFilterItem(Global.FilterTypes.filter, _CMaterialNameProperty, Global.LogicalOperators.contains, Global.Operators.or, "", true),
                    new ACFilterItem(Global.FilterTypes.parenthesisClose, null, Global.LogicalOperators.none, Global.Operators.and, null, true),
                };
            }
        }

        protected virtual List<ACSortItem> OpenContractPosDefaultSort
        {
            get
            {
                return new List<ACSortItem>()
                {
                    new ACSortItem("Material\\MaterialNo", Global.SortDirections.ascending, true),
                    new ACSortItem("TargetDeliveryDate", Global.SortDirections.ascending, true),
                };
            }
        }

        #region Filter
        public const string _CMaterialNoProperty = Material.ClassName + "\\MaterialNo";
        public const string _CMaterialNameProperty = Material.ClassName + "\\MaterialName1";
        [ACPropertyInfo(500, "FilterMaterial", "en{'Material'}de{'Material'}", Description = "Filter for the open contract line list: searches in material number and material name.")]
        public string FilterMaterial
        {
            get
            {
                return AccessOpenContractPos.NavACQueryDefinition.GetSearchValue<string>(_CMaterialNoProperty);
            }
            set
            {
                string tmp = AccessOpenContractPos.NavACQueryDefinition.GetSearchValue<string>(_CMaterialNoProperty);
                if (tmp != value)
                {
                    AccessOpenContractPos.NavACQueryDefinition.SetSearchValue<string>(_CMaterialNoProperty, value);
                    AccessOpenContractPos.NavACQueryDefinition.SetSearchValue<string>(_CMaterialNameProperty, value);
                    OnPropertyChanged("FilterMaterial");
                }
            }
        }

        public const string _CTargetDeliveryDateProperty = OutOrder.ClassName + "\\" + "TargetDeliveryDate";

        [ACPropertyInfo(501, "FilterDelivDateFrom", "en{'Contract date from'}de{'Kontraktdatum von'}", Description = "Lower bound of the target delivery date filter for open contract lines.")]
        public DateTime? FilterDelivDateFrom
        {
            get
            {
                string tmp = AccessOpenContractPos.NavACQueryDefinition.GetSearchValue<string>(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual);
                if (String.IsNullOrEmpty(tmp))
                    return null;
                return AccessOpenContractPos.NavACQueryDefinition.GetSearchValue<DateTime>(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual);
            }
            set
            {
                string tmp = AccessOpenContractPos.NavACQueryDefinition.GetSearchValue<string>(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual);
                if (String.IsNullOrEmpty(tmp))
                {
                    if (value.HasValue)
                    {
                        AccessOpenContractPos.NavACQueryDefinition.SetSearchValue<DateTime>(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual, value.Value);
                        OnPropertyChanged("FilterDelivDateFrom");
                    }
                }
                else
                {
                    if (value.HasValue)
                    {
                        DateTime tmpdt = AccessOpenContractPos.NavACQueryDefinition.GetSearchValue<DateTime>(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual);
                        if (tmpdt != value.Value)
                        {
                            AccessOpenContractPos.NavACQueryDefinition.SetSearchValue(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual, value.Value);
                            OnPropertyChanged("FilterDelivDateFrom");
                        }
                    }
                    else
                    {
                        AccessOpenContractPos.NavACQueryDefinition.SetSearchValue(_CTargetDeliveryDateProperty, Global.LogicalOperators.greaterThanOrEqual, "");
                        OnPropertyChanged("FilterDelivDateFrom");
                    }
                }
            }
        }

        public const string _CTargetDeliveryMaxDateProperty = OutOrder.ClassName + "\\" + "TargetDeliveryMaxDate";
        [ACPropertyInfo(502, "FilterDelivDateTo", "en{'Contract date to'}de{'Kontraktdatum bis'}", Description = "Upper bound of the target delivery date filter for open contract lines.")]
        public DateTime? FilterDelivDateTo
        {
            get
            {
                string tmp = AccessOpenContractPos.NavACQueryDefinition.GetSearchValue<string>(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual);
                if (String.IsNullOrEmpty(tmp))
                    return null;
                return AccessOpenContractPos.NavACQueryDefinition.GetSearchValue<DateTime>(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual);
            }
            set
            {
                string tmp = AccessOpenContractPos.NavACQueryDefinition.GetSearchValue<string>(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual);
                if (String.IsNullOrEmpty(tmp))
                {
                    if (value.HasValue)
                    {
                        AccessOpenContractPos.NavACQueryDefinition.SetSearchValue(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual, value.Value);
                        OnPropertyChanged("FilterDelivDateTo");
                    }
                }
                else
                {
                    if (value.HasValue)
                    {
                        DateTime tmpdt = AccessOpenContractPos.NavACQueryDefinition.GetSearchValue<DateTime>(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual);
                        if (tmpdt != value)
                        {
                            AccessOpenContractPos.NavACQueryDefinition.SetSearchValue(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual, value.Value);
                            OnPropertyChanged("FilterDelivDateTo");
                        }
                    }
                    else
                    {
                        AccessOpenContractPos.NavACQueryDefinition.SetSearchValue(_CTargetDeliveryDateProperty, Global.LogicalOperators.lessThanOrEqual, "");
                        OnPropertyChanged("FilterDelivDateTo");
                    }
                }
            }
        }
        #endregion

        Nullable<double> _PartialQuantity;
        [ACPropertyInfo(503, "PartialQuantity", "en{'Partial Quantity'}de{'Teilmenge'}", Description = "Optional partial quantity for the contract call-off. If empty, the full remaining quantity of the contract line is called off.")]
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

        /// <summary>
        /// Gets or sets the current in order pos.
        /// </summary>
        /// <value>The current in order pos.</value>
        [ACPropertyCurrent(401, "OpenContractPos", Description = "Currently selected open contract line used by AssignContractPos() / UnAssignContractPos().")]
        public OutOrderPos CurrentOpenContractPos
        {
            get
            {
                if (AccessOpenContractPos == null)
                    return null;
                return AccessOpenContractPos.Current;
            }
            set
            {
                if (AccessOpenContractPos != null)
                    AccessOpenContractPos.Current = value;
                OnPropertyChanged("CurrentOpenContractPos");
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

        protected List<OutOrderPos> _UnSavedUnAssignedContractPos = new List<OutOrderPos>();

        /// <summary>
        /// Gets the in order pos list.
        /// </summary>
        /// <value>The in order pos list.</value>
        [ACPropertyList(403, "OpenContractPos", Description = "List of open contract lines. Already called-off lines are excluded; unsaved revoked lines are re-added.")]
        public IEnumerable<OutOrderPos> OpenContractPosList
        {
            get
            {
                if (AccessOpenContractPos == null)
                    return null;
                if (CurrentInvoicePos != null)
                {
                    Guid[] outOrderPosIDs = CurrentInvoice.InvoicePos_Invoice.Select(c => c.OutOrderPos?.ParentOutOrderPosID ?? Guid.Empty).ToArray();
                    IEnumerable<OutOrderPos> addedPositions =
                        DatabaseApp
                        .OutOrderPos
                        .Where(c => outOrderPosIDs.Contains(c.OutOrderPosID));
                    if (addedPositions != null && addedPositions.Any())
                    {
                        if (_UnSavedUnAssignedContractPos.Any())
                            return AccessOpenContractPos.NavList.Except(addedPositions).Union(_UnSavedUnAssignedContractPos);
                        else
                            return AccessOpenContractPos.NavList.Except(addedPositions);
                    }
                    else if (_UnSavedUnAssignedContractPos.Any())
                    {
                        return AccessOpenContractPos.NavList.Union(_UnSavedUnAssignedContractPos);
                    }
                }
                return AccessOpenContractPos.NavList;
            }
        }

        /// <summary>
        /// Gets or sets the selected in order pos.
        /// </summary>
        /// <value>The selected in order pos.</value>
        [ACPropertySelected(402, "OpenContractPos", Description = "Currently selected open contract line in the contract list.")]
        public OutOrderPos SelectedOpenContractPos
        {
            get
            {
                if (AccessOpenContractPos == null)
                    return null;
                return AccessOpenContractPos.Selected;
            }
            set
            {
                if (AccessOpenContractPos != null)
                    AccessOpenContractPos.Selected = value;
                OnPropertyChanged("SelectedOpenContractPos");
                CurrentOpenContractPos = value;
            }
        }


        #endregion

        #region Report
        private ReportData _TempReportData;
        [ACPropertyInfo(9999, Description = "Temporary report data container used by the report engine during printing.")]
        public ReportData TempReportData
        {
            get
            {
                return _TempReportData;
            }
            set
            {
                _TempReportData = value;
                OnPropertyChanged("TempReportData");
            }
        }

        [ACPropertyInfo(652, Description = "Tax overview (per sales tax) of the current invoice, built by BuildInvoicePosData() for the printout.")]
        public List<MDCountrySalesTax> TaxOverviewList
        {
            get;
            set;
        }

        #endregion

        #region Tenant

        #region Tenant -> TenantCompany

        ACAccessNav<Company> _AccessTenantCompany;
        [ACPropertyAccess(100, "TenantCompany", Description = "Navigation access to tenant companies (IsTenant = true) for the issuer selection.")]
        public ACAccessNav<Company> AccessTenantCompany
        {
            get
            {
                if (_AccessTenantCompany == null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQuery(null, Const.QueryPrefix + "Company", ACType.ACIdentifier);
                    _AccessTenantCompany = navACQueryDefinition.NewAccessNav<Company>("Company", this);
                    SetAccessTenantCompanyFilter(navACQueryDefinition);
                    _AccessTenantCompany.AutoSaveOnNavigation = false;
                }
                return _AccessTenantCompany;
            }
        }

        public void SetAccessTenantCompanyFilter(ACQueryDefinition navACQueryDefinition)
        {
            ACFilterItem filter = navACQueryDefinition.ACFilterColumns.Where(c => c.PropertyName == "IsTenant").FirstOrDefault();
            if (filter == null)
            {
                filter = new ACFilterItem(Global.FilterTypes.filter, "IsTenant", Global.LogicalOperators.equal, Global.Operators.and, "true", true);
                navACQueryDefinition.ACFilterColumns.Add(filter);
            }
        }

        public void ResetAccessTenantCompanyFilter()
        {
            AccessTenantCompany.NavACQueryDefinition.ACFilterColumns.Clear();
            SetAccessTenantCompanyFilter(_AccessTenantCompany.NavACQueryDefinition);
            AccessTenantCompany.NavSearch();
        }

        public void ResetAccessTenantCompanyFilter(IOutOrder outOrder)
        {
            ResetAccessTenantCompanyFilter();
            Company tenantCompany = null;
            if (outOrder != null)
            {
                if (outOrder.IssuerCompanyAddress != null)
                    tenantCompany = outOrder.IssuerCompanyAddress.Company;
                else if (outOrder.IssuerCompanyPerson != null)
                    tenantCompany = outOrder.IssuerCompanyPerson.Company;

                if (tenantCompany != null)
                    SelectedTenantCompany = tenantCompany;

                SelectedInvoiceCompanyAddress = outOrder.IssuerCompanyAddress;
                SelectedInvoiceCompanyPerson = outOrder.IssuerCompanyPerson;
            }
        }

        /// <summary>
        /// Gets or sets the selected Company.
        /// </summary>
        /// <value>The selected Company.</value>
        [ACPropertySelected(101, "TenantCompany", "en{'Tenant'}de{'Mandant'}", Description = "Selected tenant (issuer company) of the invoice. Changing it reloads the address and person lists.")]
        public Company SelectedTenantCompany
        {
            get
            {
                if (AccessTenantCompany == null)
                    return null;
                return AccessTenantCompany.Selected;
            }
            set
            {
                if (AccessTenantCompany == null)
                    return;
                if (AccessTenantCompany.Selected != value)
                {
                    AccessTenantCompany.Selected = value;
                    _InvoiceCompanyAddressList = null;
                    _InvoiceCompanyPersonList = null;
                    OnPropertyChanged("InvoiceCompanyAddressList");
                    OnPropertyChanged("InvoiceCompanyPersonList");
                }
                OnPropertyChanged("SelectedTenantCompany");
            }
        }

        /// <summary>
        /// Gets the Company list.
        /// </summary>
        /// <value>The facility list.</value>
        [ACPropertyList(102, "TenantCompany", Description = "List of tenant companies.")]
        public IEnumerable<Company> TenantCompanyList
        {
            get
            {
                if (AccessTenantCompany == null)
                    return null;
                return AccessTenantCompany.NavList;
            }
        }

        #endregion

        #region Tenant -> InvoiceCompanyAddress
        private CompanyAddress _SelectedInvoiceCompanyAddress;
        /// <summary>
        /// Selected property for CompanyAddress
        /// </summary>
        /// <value>The selected CompanyAddress</value>
        [ACPropertySelected(9999, "InvoiceCompanyAddress", "en{'Address for Invoice'}de{'Adresse zur Rechnungstellung'}", Description = "Issuer address of the selected tenant used for the invoice.")]
        public CompanyAddress SelectedInvoiceCompanyAddress
        {
            get
            {
                return _SelectedInvoiceCompanyAddress;
            }
            set
            {
                if (_SelectedInvoiceCompanyAddress != value)
                {
                    _SelectedInvoiceCompanyAddress = value;
                    OnPropertyChanged("SelectedInvoiceCompanyAddress");
                }
            }
        }


        private List<CompanyAddress> _InvoiceCompanyAddressList;
        /// <summary>
        /// List property for CompanyAddress
        /// </summary>
        /// <value>The CompanyAddress list</value>
        [ACPropertyList(9999, "InvoiceCompanyAddress", Description = "Addresses of the selected tenant company.")]
        public List<CompanyAddress> InvoiceCompanyAddressList
        {
            get
            {
                if (_InvoiceCompanyAddressList == null)
                    _InvoiceCompanyAddressList = LoadInvoiceCompanyAddressList();
                return _InvoiceCompanyAddressList;
            }
        }

        private List<CompanyAddress> LoadInvoiceCompanyAddressList()
        {
            if (SelectedTenantCompany == null) return null;
            return SelectedTenantCompany.CompanyAddress_Company.OrderBy(c => c.Name1).ToList();

        }
        #endregion

        #region Tenant -> InvoiceCompanyPerson
        private CompanyPerson _SelectedInvoiceCompanyPerson;
        /// <summary>
        /// Selected property for CompanyPerson
        /// </summary>
        /// <value>The selected CompanyPerson</value>
        [ACPropertySelected(9999, "InvoiceCompanyPerson", "en{'Person for invoice'}de{'Person zur Rechnungstellung'}", Description = "Issuer person of the selected tenant used for the invoice.")]
        public CompanyPerson SelectedInvoiceCompanyPerson
        {
            get
            {
                return _SelectedInvoiceCompanyPerson;
            }
            set
            {
                if (_SelectedInvoiceCompanyPerson != value)
                {
                    _SelectedInvoiceCompanyPerson = value;
                    OnPropertyChanged("SelectedInvoiceCompanyPerson");
                }
            }
        }


        private List<CompanyPerson> _InvoiceCompanyPersonList;
        /// <summary>
        /// List property for CompanyPerson
        /// </summary>
        /// <value>The CompanyPerson list</value>
        [ACPropertyList(9999, "InvoiceCompanyPerson", Description = "Persons of the selected tenant company.")]
        public List<CompanyPerson> InvoiceCompanyPersonList
        {
            get
            {
                if (_InvoiceCompanyPersonList == null)
                    _InvoiceCompanyPersonList = LoadInvoiceCompanyPersonList();
                return _InvoiceCompanyPersonList;
            }
        }

        private List<CompanyPerson> LoadInvoiceCompanyPersonList()
        {
            if (SelectedTenantCompany == null) return null;
            return SelectedTenantCompany.CompanyPerson_Company.OrderBy(c => c.Name1).ThenBy(c => c.Name2).ToList();

        }
        #endregion

        #endregion

        #region Properties => Pricelist

        private PriceListMaterial _SelectedPriceListMaterial;
        [ACPropertySelected(671, "PriceListMaterial", "en{'Price lists'}de{'Preisliste'}", Description = "Selecting a price list position takes over its price into the net price of the current invoice position.")]
        public PriceListMaterial SelectedPriceListMaterial
        {
            get => _SelectedPriceListMaterial;
            set
            {
                _SelectedPriceListMaterial = value;
                if (_SelectedPriceListMaterial != null)
                {
                    CurrentInvoicePos.PriceNet = _SelectedPriceListMaterial.Price;
                }
                _SelectedPriceListMaterial = null;
                OnPropertyChanged("SelectedPriceListMaterial");
            }
        }

        private List<PriceListMaterial> _PriceListMaterialItems;
        [ACPropertyList(671, "PriceListMaterial", Description = "Price list positions offered for the price takeover into the current invoice position.")]
        public List<PriceListMaterial> PriceListMaterialItems
        {
            get
            {
                return _PriceListMaterialItems;
            }
            set
            {
                _PriceListMaterialItems = value;
                OnPropertyChanged("PriceListMaterialItems");
            }
        }

        #endregion

        #endregion

        #endregion

        #region BSO->ACMethod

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
        [ACMethodInfo(Invoice.ClassName, "en{'Activate'}de{'Aktivieren'}", 700, true, Global.ACKinds.MSMethodPrePost, Description = "Called when a tab page is activated. On the contract tab it refreshes the open contract line list once.")]
        public void OnActivate(string page)
        {
            if (!PreExecute("OnActivate"))
                return;
            switch (page)
            {
                case "*AssignContractPos":
                case "AssignContractPos":
                    if (!_ActivateInOpen)
                    {
                        _ActivateInOpen = true;
                        RefreshOpenContractPosList();
                    }
                    break;
                default:
                    break;
            }
            PostExecute("OnActivate");
        }

        #endregion

        #region Invoice
        [ACMethodCommand(Invoice.ClassName, "en{'Save'}de{'Speichern'}", (short)MISort.Save, false, Global.ACKinds.MSMethodPrePost, Description = "Saves the current invoice with all positions to the database.")]
        public async Task Save()
        {
            // Recalculate the header totals from the positions before saving, so that the
            // persisted totals can never differ from the sum of the invoice positions.
            RecalculateInvoiceTotals();
            await OnSave();
        }

        public bool IsEnabledSave()
        {
            return OnIsEnabledSave();
        }

        [ACMethodCommand(Invoice.ClassName, "en{'Undo'}de{'Nicht speichern'}", (short)MISort.UndoSave, false, Global.ACKinds.MSMethodPrePost, Description = "Discards all unsaved changes on the current invoice and its positions and refreshes the contract line list.")]
        public void UndoSave()
        {
            OnUndoSave();
        }

        public bool IsEnabledUndoSave()
        {
            return OnIsEnabledUndoSave();
        }

        protected override void OnPostSave()
        {
            _UnSavedUnAssignedContractPos = new List<OutOrderPos>();
        }

        protected override void OnPostUndoSave()
        {
            _UnSavedUnAssignedContractPos = new List<OutOrderPos>();
            RefreshOpenContractPosList();
            if (CurrentInvoice != null && CurrentInvoice.EntityState != EntityState.Added)
                CurrentInvoice.InvoicePos_Invoice.AutoLoad(CurrentInvoice.InvoicePos_InvoiceReference, CurrentInvoice);
            OnPropertyChanged("InvoicePosList");
            base.OnPostUndoSave();
        }


        [ACMethodInteraction(Invoice.ClassName, "en{'Load'}de{'Laden'}", (short)MISort.Load, false, "SelectedInvoice", Global.ACKinds.MSMethodPrePost, Description = "Reloads the selected invoice with all positions and addresses from the database (for background changes by other users).")]
        public void Load(bool requery = false)
        {
            if (!PreExecute("Load"))
                return;
            LoadEntity<Invoice>(requery, () => SelectedInvoice, () => CurrentInvoice, c => CurrentInvoice = c,
                        DatabaseApp.Invoice
                        .Include(c => c.InvoicePos_Invoice)
                        .Include(c => c.DeliveryCompanyAddress)
                        .Include(c => c.BillingCompanyAddress)
                        .Include(c => c.OutOrder)
                        .Include(c => c.IssuerCompanyAddress)
                        .Include(c => c.IssuerCompanyPerson)
                        .Where(c => c.InvoiceID == SelectedInvoice.InvoiceID));
            PostExecute("Load");
        }

        public bool IsEnabledLoad()
        {
            return SelectedInvoice != null;
        }

        [ACMethodInteraction(Invoice.ClassName, Const.New, (short)MISort.New, true, "SelectedOutOrder", Global.ACKinds.MSMethodPrePost, Description = "Creates a new invoice with a new invoice number, default report templates and issuer data from the user settings, and makes it the current invoice.")]
        public void New()
        {
            string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(Invoice), Invoice.NoColumnName, Invoice.FormatNewNo, this);
            Invoice newInvoice = Invoice.NewACObject(DatabaseApp, null, secondaryKey);
            newInvoice.XMLDesignStart = OutDeliveryNoteManager.GetDefaultTemplate();
            newInvoice.XMLDesignEnd = OutDeliveryNoteManager.GetDefaultTemplate();
            if (CurrentUserSettings != null)
            {
                newInvoice.IssuerCompanyAddress = CurrentUserSettings.InvoiceCompanyAddress;
                newInvoice.IssuerCompanyPerson = CurrentUserSettings.InvoiceCompanyPerson;
            }
            DatabaseApp.Invoice.Add(newInvoice);
            if (AccessPrimary != null)
                AccessPrimary.NavList.Add(newInvoice);
            CurrentInvoice = newInvoice;
        }

        public bool IsEnabledNew()
        {
            return true;
        }

        [ACMethodInteraction(Invoice.ClassName, Const.Delete, (short)MISort.Delete, true, "CurrentOutOrder", Global.ACKinds.MSMethodPrePost, Description = "Deletes the current invoice with all positions after confirmation (Question50061) and selects the first remaining invoice.")]
        public async void Delete()
        {
            if (!PreExecute("Delete"))
                return;
            if (await Root.Messages.QuestionAsync(this, "Question50061", Global.MsgResult.Yes, false, CurrentInvoice.InvoiceNo) == Global.MsgResult.Yes)
            {
                List<InvoicePos> items = CurrentInvoice.InvoicePos_Invoice.ToList();
                foreach (var item in items)
                    item.DeleteACObject(DatabaseApp, false);
                Msg msg = CurrentInvoice.DeleteACObject(DatabaseApp, true);
                if (msg != null)
                {
                    await Messages.MsgAsync(msg);
                    return;
                }
                if (AccessPrimary == null)
                    return;
                AccessPrimary.NavList.Remove(CurrentInvoice);
                SelectedInvoice = AccessPrimary.NavList.FirstOrDefault();
                Load();
            }
            PostExecute("Delete");

        }

        public bool IsEnabledDelete()
        {
            return CurrentInvoice != null;
        }

        /// <summary>
        /// Creates a storno (credit note) for the current invoice and optionally a corrected reissue.
        /// Step 1: Issue a credit note that reverses the original incorrect invoice.
        /// Step 2 (optional): Issue a new corrected invoice referencing the original incorrect invoice.
        /// The documents themselves are created by <see cref="CreateStornoInvoices"/>, which derived
        /// business objects can override to implement a different cancellation model.
        /// </summary>
        [ACMethodCommand(Invoice.ClassName, "en{'Storno'}de{'Stornieren'}", 1071, true, Global.ACKinds.MSMethodPrePost, Description = "Creates a credit note (type 381) reversing the current invoice and optionally (Question50123) a corrected reissue invoice (type 384) referencing the original.")]
        public async void StornoInvoice()
        {
            if (!PreExecute("StornoInvoice"))
                return;

            if (CurrentInvoice == null)
            {
                PostExecute("StornoInvoice");
                return;
            }

            // Ask the user if they also want to create a corrected reissue
            // Would you like to generate an additional correction invoice along with the cancellation? Selecting "No" will generate only a credit note.
            bool createCorrectedInvoice = await Root.Messages.QuestionAsync(this, "Question50123", Global.MsgResult.Yes, false) == Global.MsgResult.Yes;

            try
            {
                Invoice originalInvoice = CurrentInvoice;
                Invoice stornoInvoice;
                Invoice correctedInvoice;
                CreateStornoInvoices(originalInvoice, createCorrectedInvoice, out stornoInvoice, out correctedInvoice);

                // Refresh the navigation list
                if (AccessPrimary != null)
                {
                    AccessPrimary.NavList.Add(stornoInvoice);
                    if (correctedInvoice != null)
                        AccessPrimary.NavList.Add(correctedInvoice);
                    OnPropertyChanged("InvoiceList");
                }

                // Select the storno invoice and set the e-invoice type via callback
                CurrentInvoice = stornoInvoice;
                OnStornoCreated(stornoInvoice, correctedInvoice);
            }
            catch (Exception ex)
            {
                await Messages.ExceptionAsync(this, ex.Message, true);
            }

            PostExecute("StornoInvoice");
        }

        /// <summary>
        /// Creates the storno documents for the given original invoice.
        /// The default implementation creates a credit note (type 381) that reverses the original invoice
        /// and, when requested, a corrected reissue invoice (type 384) referencing the original invoice.
        /// Derived business objects can override this method to implement a different cancellation model
        /// (e.g. a single negative invoice or a country-specific document type) without changing this
        /// neutral business object.
        /// </summary>
        /// <param name="originalInvoice">The invoice to be cancelled</param>
        /// <param name="createCorrectedInvoice">True when the user confirmed that an additional corrected reissue should be created</param>
        /// <param name="stornoInvoice">The created storno/credit note invoice that reverses the original invoice</param>
        /// <param name="correctedInvoice">The created corrected reissue invoice or null when none was requested</param>
        protected virtual void CreateStornoInvoices(Invoice originalInvoice, bool createCorrectedInvoice, out Invoice stornoInvoice, out Invoice correctedInvoice)
        {
            // InvoiceType.CreditNote = 381 (UN/EDIFACT 381)
            stornoInvoice = OutDeliveryNoteManager.CopyInvoiceForStorno(DatabaseApp, originalInvoice, 381, originalInvoice);

            correctedInvoice = null;
            if (createCorrectedInvoice)
            {
                // InvoiceType.Correction = 384 (UN/EDIFACT 384)
                correctedInvoice = OutDeliveryNoteManager.CopyInvoiceForStorno(DatabaseApp, originalInvoice, 384, originalInvoice);
            }
        }

        /// <summary>
        /// Callback after a storno invoice has been created. Overridden in subclasses (e.g. BSOEInvoice)
        /// to set the SelectedCurrentEInvoiceType.
        /// </summary>
        protected virtual void OnStornoCreated(Invoice stornoInvoice, Invoice correctedInvoice)
        {
            // Base implementation does nothing
        }

        public bool IsEnabledStornoInvoice()
        {
            return CurrentInvoice != null;
        }

        [ACMethodCommand(Invoice.ClassName, "en{'Search'}de{'Suchen'}", (short)MISort.Search, Description = "Executes the invoice search with the current filters and refreshes the InvoiceList property.")]
        public void Search()
        {
            if (AccessPrimary == null)
                return;
            AccessPrimary.NavSearch(DatabaseApp);
            OnPropertyChanged("InvoiceList");
        }

        [ACMethodCommand("ExchangeRate", "en{'Update Exchange Rate'}de{'Wechselkurs aktualisieren'}", 850, true, Description = "Refreshes the exchange rate of the current invoice. Warns if no valid exchange rate exists for the invoice date.")]
        public void UpdateExchangeRate()
        {
            if (!IsEnabledUpdateExchangeRate())
                return;
            CurrentInvoice.UpdateExchangeRate();
            if (!CurrentInvoice.IsExchangeRateValid)
            {
                this.Messages.WarningAsync(this, "Please open the businesss object for exchange rates and add a exchange rate for this invoice date", true);
            }
        }

        public bool IsEnabledUpdateExchangeRate()
        {
            if (CurrentInvoice == null)
                return false;
            return !CurrentInvoice.IsExchangeRateValid;
        }

        [ACMethodCommand("AssignAlternativeCurrency", "en{'Alternative Currency'}de{'Alternative Währung'}", (short)300, Description = "Opens the dialog for assigning an alternative currency (exchange rate) to the current invoice.")]
        public async Task AssignAlternativeCurrency()
        {
            await ShowDialogAsync(this, "AssignAlternativeCurrency");
        }

        public bool IsEnabledAssignAlternativeCurrency()
        {
            if (CurrentInvoice == null)
                return false;
            return true;
        }

        [ACMethodCommand("AssignAlternativeCurrency", Const.Ok, (short)301, Description = "Dialog OK: assigns the selected alternative exchange rate to the current invoice and closes the dialog.")]
        public void DialogAssignAlternativeCurrencyOK()
        {
            if (CurrentInvoice != null)
                CurrentInvoice.MDCurrencyExchange = _SelectedAlternativeCurrExch;
            CloseTopDialog();
            _SelectedAlternativeCurrExch = null;
        }

        [ACMethodCommand("AssignAlternativeCurrency", Const.Cancel, (short)302, Description = "Dialog Cancel: closes the alternative currency dialog without changes.")]
        public void DialogAssignAlternativeCurrencyCancel()
        {
            _SelectedAlternativeCurrExch = null;
            CloseTopDialog();
        }
        #endregion

        #region InvoicePos


        [ACMethodInteraction(InvoicePos.ClassName, "en{'New Item'}de{'Neue Position'}", (short)MISort.New, true, "SelectedInvoicePos", Global.ACKinds.MSMethodPrePost, Description = "Creates a new invoice position on the current invoice with the default report template and selects it.")]
        public void NewInvoicePos()
        {
            if (!PreExecute("NewInvoicePos"))
                return;
            // Einfügen einer neuen Eigenschaft und der aktuellen Eigenschaften zuweisen
            var invoicePos = InvoicePos.NewACObject(DatabaseApp, CurrentInvoice);
            invoicePos.XMLDesign = OutDeliveryNoteManager.GetDefaultTemplate();
            // Notify the list FIRST, so the DataGrid sees the new item in its ItemsSource
            // when the Current/Selected bindings are updated. Otherwise the grid coerces
            // the selection back to null (item not yet in ItemsSource) and the new row
            // is not shown as selected (same pattern as BSOOutOffer.NewOutOfferPos).
            OnPropertyChanged("InvoicePosList");
            SelectedInvoicePos = invoicePos;
            CurrentInvoicePos = invoicePos;
            PostExecute("NewInvoicePos");
        }

        public bool IsEnabledNewInvoicePos()
        {
            return CurrentInvoice != null;
        }

        [ACMethodInteraction(InvoicePos.ClassName, "en{'Delete Item'}de{'Position löschen'}", (short)MISort.Delete, true, "CurrentInvoicePos", Global.ACKinds.MSMethodPrePost, Description = "Deletes the current invoice position. If it is a contract call-off, the call-off is revoked first. Renumbering follows automatically.")]
        public void DeleteInvoicePos()
        {
            if (!PreExecute("DeleteInvoicePos"))
                return;
            if (IsEnabledUnAssignContractPos())
            {
                UnAssignContractPos();
            }
            else
            {
                Msg msg = CurrentInvoicePos.DeleteACObject(DatabaseApp, true);
                if (msg != null)
                {
                    Messages.MsgAsync(msg);
                    return;
                }
                else
                    CurrentInvoice.InvoicePos_Invoice.Remove(CurrentInvoicePos);
                CurrentInvoice.RenumberSequence(1);
                // Clear Current/Selected BEFORE raising the list notification, so the DataGrid
                // doesn't try to restore a selection on the deleted entity.
                CurrentInvoicePos = null;
                SelectedInvoicePos = null;
                OnPropertyChanged("InvoicePosList");
                SelectedInvoicePos = CurrentInvoice.InvoicePos_Invoice.FirstOrDefault();
                CurrentInvoicePos = SelectedInvoicePos;
            }
            // The removed position cannot notify a property change any more, so recalculate the
            // invoice header totals explicitly (same pattern as BSOOutOrder.DeleteOutOrderPos).
            RecalculateInvoiceTotals();
            PostExecute("DeleteInvoicePos");
        }

        public bool IsEnabledDeleteInvoicePos()
        {
            return CurrentInvoice != null && CurrentInvoicePos != null;
        }
        #endregion

        #region Assign / Unassign Contract lines

        [ACMethodInteraction("OpenContractPos", "en{'Filter'}de{'Filter'}", 800, false, Description = "Opens the filter dialog for the open contract line list and refreshes the list on confirmation.")]
        public async Task<bool> FilterDialogContractPos()
        {
            bool result = await AccessOpenContractPos.ShowACQueryDialog();
            if (result)
            {
                RefreshOpenContractPosList();
            }
            return result;
        }


        [ACMethodInfo("OpenContractPos", "en{'Find contract lines'}de{'Kontraktpos. suchen'}", 801, false, Description = "Re-executes the search for open contract lines with the current filters.")]
        public void RefreshOpenContractPosList()
        {
            if (_ActivateInOpen && AccessOpenContractPos != null)
                AccessOpenContractPos.NavSearch(DatabaseApp);
            OnPropertyChanged("OpenContractPosList");
        }

        /// <summary>
        /// Assigns the in order pos.
        /// </summary>
        [ACMethodCommand("OpenContractPos", "en{'Call off contract line'}de{'Kontraktposition abrufen'}", 802, true, Description = "Calls off the selected contract line: creates a new invoice position with material and quantity (PartialQuantity or full remaining quantity) and a child order position under the contract line. With AssignToCurrentPosition the quantity is added to the current invoice position instead.")]
        public virtual void AssignContractPos()
        {
            if (!IsEnabledAssignContractPos())
                return;

            double quantity = PartialQuantity != null ? (PartialQuantity ?? 0) : CurrentOpenContractPos.TargetQuantityUOM;
            InvoicePos pos = null;
            if (AssignToCurrentPosition)
            {
                pos = CurrentInvoicePos;
                pos.TargetQuantityUOM += quantity;
            }
            else
            {
                pos = InvoicePos.NewACObject(DatabaseApp, CurrentInvoice);
                pos.XMLDesign = OutDeliveryNoteManager.GetDefaultTemplate();
                pos.Material = CurrentOpenContractPos.Material;
                pos.TargetQuantityUOM = quantity;
                CurrentInvoice.RenumberSequence(1);
            }

            if (_UnSavedUnAssignedContractPos.Contains(CurrentOpenContractPos))
                _UnSavedUnAssignedContractPos.Remove(CurrentOpenContractPos);

            OutOrderPos childPos = OutOrderPos.NewACObject(DatabaseApp, CurrentOpenContractPos);
            childPos.TargetQuantityUOM = quantity;
            pos.OutOrderPos = childPos;

            OnPropertyChanged("InvoicePosList");
            RefreshOpenContractPosList();
            PartialQuantity = null;
            // The created position is not the CurrentInvoicePos while its properties were set,
            // so no property-change recalculation happened yet.
            RecalculateInvoiceTotals();
        }

        public bool IsEnabledAssignContractPos()
        {
            return
                 CurrentOpenContractPos != null
                 && IsCurrentContractPosNotAssigned
                 && CurrentInvoice != null
                 &&
                 (
                    !AssignToCurrentPosition
                    || (CurrentInvoicePos != null && CurrentInvoicePos.OutOrderPos == null && CurrentInvoicePos.MaterialID == CurrentOpenContractPos.MaterialID)
                 );
        }

        public bool IsCurrentContractPosNotAssigned
        {
            get
            {
                if (CurrentOpenContractPos == null) return false;
                Guid[] outOrderPosIDs = CurrentInvoice.InvoicePos_Invoice.Select(c => c.OutOrderPos?.ParentOutOrderPosID ?? Guid.Empty).ToArray();
                return !outOrderPosIDs.Contains(CurrentOpenContractPos.OutOrderPosID);
            }
        }

        private bool _AssignToCurrentPosition;

        [ACPropertyInfo(805, "AssignToCurrentPosition", "en{'Assign to current position'}de{'Der aktuellen Position zuweisen'}", Description = "If true, AssignContractPos() adds the called-off quantity to the current invoice position instead of creating a new one.")]
        public bool AssignToCurrentPosition
        {
            get
            {
                return _AssignToCurrentPosition;
            }
            set
            {
                if (_AssignToCurrentPosition != value)
                {
                    _AssignToCurrentPosition = value;
                    OnPropertyChanged("AssignToCurrentPosition");
                }
            }
        }

        /// <summary>
        /// Unassigns the in order pos.
        /// </summary>
        [ACMethodCommand("OpenContractPos", "en{'Revise contract'}de{'Kontraktabruf revidieren'}", 803, true, Description = "Revokes the contract call-off of the current invoice position: deletes the child order position and makes the contract line available again.")]
        public void UnAssignContractPos()
        {
            if (!IsEnabledUnAssignContractPos())
                return;
            OutOrderPos parentOutOrderPos = null;
            Msg result = null;
            try
            {
                parentOutOrderPos = CurrentInvoicePos.OutOrderPos.OutOrderPos1_ParentOutOrderPos;
                result = CurrentInvoicePos.OutOrderPos.DeleteACObject(DatabaseApp, false);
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

                Messages.LogException("BSOInvoice", "UnAssignContractPos", msg);
                return;
            }

            if (result == null && parentOutOrderPos != null)
            {
                CurrentInvoicePos.OutOrderPos = null;
                CurrentInvoicePos.OutOrderPos = null;
                if (!_UnSavedUnAssignedContractPos.Contains(parentOutOrderPos))
                    _UnSavedUnAssignedContractPos.Add(parentOutOrderPos);
            }

            OnPropertyChanged("OutOrderPosList");
            RefreshOpenContractPosList();
            PartialQuantity = null;
        }

        /// <summary>
        /// Determines whether [is enabled unassign in order pos].
        /// </summary>
        /// <returns><c>true</c> if [is enabled unassign in order pos]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledUnAssignContractPos()
        {
            return CurrentInvoicePos != null && CurrentInvoicePos.OutOrderPosID != null;
        }

        #endregion

        #region Properties => Report

        private ACComponent _BSOInvoiceReportHandler;
        public ACComponent BSOInvoiceReportHandler
        {
            get
            {
                return _BSOInvoiceReportHandler;
            }
        }

        #endregion

        #region Methods => Report

        [ACPropertyInfo(650, Description = "Data positions of the current invoice prepared for the printout (filled by BuildInvoicePosData()).")]
        public List<InvoicePos> InvoiceDataList
        {
            get;
            set;
        }

        [ACPropertyInfo(651, Description = "Discount positions of the current invoice prepared for the printout (filled by BuildInvoicePosData()).")]
        public List<InvoicePos> InvoiceDiscountList
        {
            get;
            set;
        }

        public void BuildInvoicePosData(string langCode)
        {
            if (CurrentInvoice == null)
                return;

            List<InvoicePos> posData = new List<InvoicePos>();

            //foreach (var invoicePos in CurrentInvoice.InvoicePos_Invoice.Where(c => c.GroupInvoicePosID == null && c.PriceNet >= 0).OrderBy(p => p.Position))
            foreach (var invoicePos in CurrentInvoice.InvoicePos_Invoice.Where(c => c.Sequence < 1000).OrderBy(p => p.Position))
            {
                posData.Add(invoicePos);
                //BuildInvoicePosDataRecursive(posData, invoicePos.Items);
                //if (invoicePos.GroupSum)
                //{
                //    InvoicePos sumPos = new InvoicePos();
                //    sumPos.TotalPricePrinted = invoicePos.Items.Sum(c => c.TotalPrice).ToString("N");
                //    sumPos.MaterialNo = Root.Environment.TranslateMessageLC(this, "Info50063", langCode) + invoicePos.Material.MaterialNo; // Info50063.
                //    sumPos.Sequence = invoicePos.Sequence;
                //    sumPos.GroupSum = invoicePos.GroupSum;
                //    posData.Add(sumPos);
                //}
            }

            InvoiceDataList = posData;
            InvoiceDiscountList = CurrentInvoice.InvoicePos_Invoice.Where(c => c.PriceNet < 0 && c.Sequence >= 1000).OrderBy(s => s.Sequence).ToList();
            if (InvoiceDiscountList != null && InvoiceDiscountList.Any())
            {
                //OutOfferPosDiscountList.Add(new OutOfferPos() { Comment = "Rabatt in Summe:", PriceNet = (decimal)CurrentInvoice.PosPriceNetDiscount });
                InvoiceDiscountList.Add(new InvoicePos() { Comment = Root.Environment.TranslateMessageLC(this, "Info50064", langCode), PriceNet = (decimal)CurrentInvoice.PosPriceNetTotal }); //Info50064.
            }

            OutDeliveryNoteManager.CalculateTaxOverview(this, CurrentInvoice, CurrentInvoice.InvoicePos_Invoice.Select(c => (IOutOrderPos)c).ToList());
        }

        private void BuildInvoicePosDataRecursive(List<InvoicePos> posDataList, IEnumerable<InvoicePos> invoicePosList)
        {
            foreach (var invoicePos in invoicePosList.Where(c => c.Sequence < 1000).OrderBy(p => p.Position))
            {
                posDataList.Add(invoicePos);
                //BuildInvoicePosDataRecursive(posDataList, invoicePos.Items);
            }
        }

        public override void OnPrintingPhase(object reportEngine, ACPrintingPhase printingPhase)
        {
            string childName = "BSOInvoiceReportHandler_Child";
            ACComponent childBSO = ACUrlCommand("BSOInvoiceReportHandler_Child") as ACComponent;
            if (childBSO == null)
                childBSO = StartComponent(childName, null, new object[] { }) as ACComponent;
            _BSOInvoiceReportHandler = childBSO;

            if (BSOInvoiceReportHandler != null)
                BSOInvoiceReportHandler.OnPrintingPhase(reportEngine, printingPhase);
        }

        #endregion

        #region Dialog
        [ACMethodInfo("Dialog", "en{'Dialog Invoice'}de{'Dialog Rechnung'}", (short)MISort.QueryPrintDlg, Description = "Opens the invoice dialog filtered to the given invoice number (e.g. called from order monitoring) and stops the component afterwards.")]
        public async Task ShowDialogOrder(string invoiceNo)
        {
            if (AccessPrimary == null)
                return;
            ACFilterItem filterItem = AccessPrimary.NavACQueryDefinition.ACFilterColumns.Where(c => c.PropertyName == "InvoiceNo").FirstOrDefault();
            if (filterItem == null)
            {
                filterItem = new ACFilterItem(Global.FilterTypes.filter, "InvoiceNo", Global.LogicalOperators.contains, Global.Operators.and, invoiceNo, false);
                AccessPrimary.NavACQueryDefinition.ACFilterColumns.Insert(0, filterItem);
            }
            else
                filterItem.SearchWord = invoiceNo;

            this.Search();
            await ShowDialogAsync(this, "DisplayOrderDialog");
            await this.ParentACComponent.StopComponent(this);
        }

        [ACMethodInfo("Dialog", "en{'Dialog Invoice'}de{'Dialog Rechnung'}", (short)MISort.QueryPrintDlg + 1, Description = "Opens the invoice dialog for the invoice referenced by the given PAOrderInfo (entity Invoice).")]
        public async Task ShowDialogOrderInfo(PAOrderInfo paOrderInfo)
        {
            if (AccessPrimary == null || paOrderInfo == null)
                return;

            Invoice invoice = null;
            foreach (var entry in paOrderInfo.Entities)
            {
                if (entry.EntityName == Invoice.ClassName)
                {
                    invoice = this.DatabaseApp.Invoice
                        .Where(c => c.InvoiceID == entry.EntityID)
                        .FirstOrDefault();
                }
            }

            if (invoice == null)
                return;

            await ShowDialogOrder(invoice.InvoiceNo);
        }

        [ACMethodCommand("Dialog", Const.Ok, (short)MISort.Okay, Description = "Dialog OK: closes the invoice dialog.")]
        public void DialogOK()
        {
            //DialogResult = new VBDialogResult();
            //DialogResult.SelectedCommand = eMsgButton.OK;
            //DialogResult.ReturnValue = CurrentDeliveryNote;
            CloseTopDialog();
        }

        [ACMethodCommand("Dialog", Const.Cancel, (short)MISort.Cancel, Description = "Dialog Cancel: closes the invoice dialog.")]
        public void DialogCancel()
        {
            //DialogResult = new VBDialogResult();
            //DialogResult.SelectedCommand = eMsgButton.Cancel;
            CloseTopDialog();
        }
        #endregion

        #region Execute-Helper-Handlers

        protected override bool HandleExecuteACMethod(out object result, AsyncMethodInvocationMode invocationMode, string acMethodName, core.datamodel.ACClassMethod acClassMethod, params object[] acParameter)
        {
            result = null;
            switch (acMethodName)
            {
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
                case nameof(AssignContractPos):
                    AssignContractPos();
                    return true;
                case nameof(IsEnabledAssignContractPos):
                    result = IsEnabledAssignContractPos();
                    return true;
                case nameof(UnAssignContractPos):
                    UnAssignContractPos();
                    return true;
                case nameof(IsEnabledUnAssignContractPos):
                    result = IsEnabledUnAssignContractPos();
                    return true;
                case nameof(RefreshOpenContractPosList):
                    RefreshOpenContractPosList();
                    return true;
                case nameof(FilterDialogContractPos):
                    result = FilterDialogContractPos();
                    return true;
                case nameof(UpdateExchangeRate):
                    UpdateExchangeRate();
                    return true;
                case nameof(IsEnabledUpdateExchangeRate):
                    result = IsEnabledUpdateExchangeRate();
                    return true;
                case nameof(AssignAlternativeCurrency):
                    result = AssignAlternativeCurrency();
                    return true;
                case nameof(IsEnabledAssignAlternativeCurrency):
                    result = IsEnabledAssignAlternativeCurrency();
                    return true;
                case nameof(DialogAssignAlternativeCurrencyOK):
                    DialogAssignAlternativeCurrencyOK();
                    return true;
                case nameof(DialogAssignAlternativeCurrencyCancel):
                    DialogAssignAlternativeCurrencyCancel();
                    return true;
                case nameof(ShowDialogOrder):
                    result = ShowDialogOrder((String)acParameter[0]);
                    return true;
                case nameof(ShowDialogOrderInfo):
                    result = ShowDialogOrderInfo((PAOrderInfo)acParameter[0]);
                    return true;
                case nameof(DialogOK):
                    DialogOK();
                    return true;
                case nameof(DialogCancel):
                    DialogCancel();
                    return true;
                case nameof(NewInvoicePos):
                    NewInvoicePos();
                    return true;
                case nameof(IsEnabledNewInvoicePos):
                    result = IsEnabledNewInvoicePos();
                    return true;
                case nameof(DeleteInvoicePos):
                    DeleteInvoicePos();
                    return true;
                case nameof(IsEnabledDeleteInvoicePos):
                    result = IsEnabledDeleteInvoicePos();
                    return true;
                case nameof(StornoInvoice):
                    StornoInvoice();    
                    return true;
                case nameof(IsEnabledStornoInvoice):
                    result = IsEnabledStornoInvoice();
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
                    return new string[] { nameof(ACState), nameof(SelectedInvoice) };
                #endregion

                #region Delete
                case nameof(Delete):
                case nameof(IsEnabledDelete):
                    return new string[] { nameof(CurrentInvoice) };
                #endregion

                #region ContractPos operations
                case nameof(AssignContractPos):
                case nameof(IsEnabledAssignContractPos):
                case nameof(UnAssignContractPos):
                case nameof(IsEnabledUnAssignContractPos):
                case nameof(RefreshOpenContractPosList):
                case nameof(FilterDialogContractPos):
                    return new string[] { nameof(ACState), nameof(SelectedInvoice), nameof(SelectedOpenContractPos) };
                #endregion

                #region Exchange Rate / Currency
                case nameof(UpdateExchangeRate):
                case nameof(IsEnabledUpdateExchangeRate):
                    return new string[] { nameof(ACState), nameof(SelectedInvoice), nameof(SelectedAlternativeCurrExch) };
                case nameof(AssignAlternativeCurrency):
                case nameof(IsEnabledAssignAlternativeCurrency):
                case nameof(DialogAssignAlternativeCurrencyOK):
                case nameof(DialogAssignAlternativeCurrencyCancel):
                    return new string[] { nameof(ACState), nameof(SelectedInvoice), nameof(SelectedAlternativeCurrExch) };
                #endregion

                #region Dialog / Order
                case nameof(ShowDialogOrder):
                case nameof(ShowDialogOrderInfo):
                    return new string[] { nameof(ACState), nameof(SelectedInvoice) };
                case nameof(DialogOK):
                case nameof(DialogCancel):
                    return new string[] { nameof(ACState) };
                #endregion

                #region InvoicePos operations
                case nameof(NewInvoicePos):
                case nameof(IsEnabledNewInvoicePos):
                    return new string[] { nameof(InitState) };
                case nameof(DeleteInvoicePos):
                case nameof(IsEnabledDeleteInvoicePos):
                    return new string[] { nameof(CurrentInvoicePos) };
                #endregion

                #region Storno Invoice
                case nameof(StornoInvoice):
                case nameof(IsEnabledStornoInvoice):
                    return new string[] { nameof(CurrentInvoice) };
                #endregion
            }
            return base.GetPropsToObserveForIsEnabled(acMethodName);
        }

        #endregion
        
        #endregion
    }
}
