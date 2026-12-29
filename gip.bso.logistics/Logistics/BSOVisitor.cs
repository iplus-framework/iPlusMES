// Copyright (c) 2024, gipSoft d.o.o.
// Licensed under the GNU GPLv3 License. See LICENSE file in the project root for full license information.
// ***********************************************************************
// Assembly         : gip.bso.logistics
// Author           : DLisak
// Created          : 10-16-2012
//
// Last Modified By : DLisak
// Last Modified On : 10-16-2012
// ***********************************************************************
// <copyright file="BSOVisitor.cs" company="gip mbh, Oftersheim, Germany">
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

namespace gip.bso.logistics
{
    /// <summary>
    /// Businessobject or App for the visitor registration (Visitor and VisitorVoucher records).
    /// To search records enter the search string in the SearchWord property.
    /// The database result is copied to the VisitorList property.
    /// Then call the NavigateFirst() method to set CurrentVisitor with the first record in the list.
    /// CurrentVisitor is used to display and edit the currently selected visitor.
    /// Property changes should always be made to CurrentVisitor and when all field values have been changed, the Save() method should be called to save the changes in the database before navigating to the next record or creating a new record.
    /// The New() method creates a new visitor record, generates a new visitor number and assigns the new entity object to the CurrentVisitor property.
    /// Fill in the visited company (VisitorCompany), the visitor person (VisitorCompanyPerson), the scheduled time range (ScheduledFromDate/ScheduledToDate) and optionally the vehicle (VehicleFacility) and trailer (TrailerFacility).
    /// The Delete() method deletes the current visitor provided there are no foreign key relationships from other tables.
    /// The Load() method updates the CurrentVisitor object with fresh database data if another user has made changes in the background.
    /// The VisitorVoucherList property contains the visitor vouchers of the current visitor; the LoadVisitorVoucher() method loads the selected voucher into the CurrentVisitorVoucher property.
    /// The AssignVisitorCard() method opens a dialog to assign a free visitor card (from the AssignVisitorCardList property) to the current visitor; confirm with AssignVisitorCardOK() or leave with AssignVisitorCardCancel().
    /// The UnassignVisitorCard() method releases the assigned visitor card of the current visitor and saves the change immediately.
    /// The CompanyList property contains all customer companies, the CustomerCompanyAddressList and DeliveryCompanyAddressList properties the house respectively delivery addresses of the visited company.
    /// The FacilityVehicleList property contains the registered vehicles (facilities of the vehicle type).
    /// The ShowDialogNewVisitor() method opens the visitor dialog for a quick registration: it creates a new visitor (New()), shows the VisitorDialog design and returns the result via DialogOK() (returns the visitor) or DialogCancel() (deletes the new visitor).
    /// Visit the https://github.com/search?q=org%3Aiplus-framework%20BSOVisitor&amp;type=code on github to read the source code and get a full understanding, or use the github MCP API and search for the class name.
    /// </summary>
    [ACClassInfo(Const.PackName_VarioLogistics, "en{'Visitor Registration'}de{'Besucher Registrierung'}", Global.ACKinds.TACBSO, Global.ACStorableTypes.NotStorable, true, true, Const.QueryPrefix + Visitor.ClassName,
        Description = @"Businessobject or App for the visitor registration (Visitor and VisitorVoucher records).
        To search records enter the search string in the SearchWord property.
        The database result is copied to the VisitorList property.
        Then call the NavigateFirst() method to set CurrentVisitor with the first record in the list.
        CurrentVisitor is used to display and edit the currently selected visitor.
        Property changes should always be made to CurrentVisitor and when all field values have been changed, the Save() method should be called to save the changes in the database before navigating to the next record or creating a new record.
        The New() method creates a new visitor record, generates a new visitor number and assigns the new entity object to the CurrentVisitor property.
        Fill in the visited company (VisitorCompany), the visitor person (VisitorCompanyPerson), the scheduled time range (ScheduledFromDate/ScheduledToDate) and optionally the vehicle (VehicleFacility) and trailer (TrailerFacility).
        The Delete() method deletes the current visitor provided there are no foreign key relationships from other tables.
        The Load() method updates the CurrentVisitor object with fresh database data if another user has made changes in the background.
        The VisitorVoucherList property contains the visitor vouchers of the current visitor; the LoadVisitorVoucher() method loads the selected voucher into the CurrentVisitorVoucher property.
        The AssignVisitorCard() method opens a dialog to assign a free visitor card (from the AssignVisitorCardList property) to the current visitor; confirm with AssignVisitorCardOK() or leave with AssignVisitorCardCancel().
        The UnassignVisitorCard() method releases the assigned visitor card of the current visitor and saves the change immediately.
        The CompanyList property contains all customer companies, the CustomerCompanyAddressList and DeliveryCompanyAddressList properties the house respectively delivery addresses of the visited company.
        The FacilityVehicleList property contains the registered vehicles (facilities of the vehicle type).
        The ShowDialogNewVisitor() method opens the visitor dialog for a quick registration: it creates a new visitor (New()), shows the VisitorDialog design and returns the result via DialogOK() (returns the visitor) or DialogCancel() (deletes the new visitor).
        Visit the https://github.com/search?q=org%3Aiplus-framework%20BSOVisitor&type=code on github to read the source code and get a full understanding, or use the github MCP API and search for the class name.
        ")]
    public class BSOVisitor : ACBSOvbNav
    {
        #region c´tors

        /// <summary>
        /// Initializes a new instance of the <see cref="BSOVisitor"/> class.
        /// </summary>
        /// <param name="acType">Type of the ac.</param>
        /// <param name="content">The content.</param>
        /// <param name="parentACObject">The parent AC object.</param>
        /// <param name="parameter">The parameter.</param>
        /// <param name="acIdentifier">The ac identifier.</param>
        public BSOVisitor(gip.core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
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

            Search();
            return true;
        }

        public override async Task<bool> ACDeInit(bool deleteACClassTask = false)
        {
            this._AccessFacilityVehicle = null;
            this._AccessVisitorVoucher = null;
            this._CurrentAssignVisitorCard = null;
            this._CurrentVisitorVoucher = null;
            this._SelectedVisitorVoucher = null;
            this._AssignVisitorCardList = null;
            var b = await base.ACDeInit(deleteACClassTask);
            if (_AccessVisitorVoucher != null)
            {
                await _AccessVisitorVoucher.ACDeInit(false);
                _AccessVisitorVoucher = null;
            }
            if (_AccessFacilityVehicle != null)
            {
                await _AccessFacilityVehicle.ACDeInit(false);
                _AccessFacilityVehicle = null;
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

        #region Visitor
        public override IAccessNav AccessNav { get { return AccessPrimary; } }
        /// <summary>
        /// The _ access primary
        /// </summary>
        ACAccessNav<Visitor> _AccessPrimary;
        /// <summary>
        /// Gets the access primary.
        /// </summary>
        /// <value>The access primary.</value>
        [ACPropertyAccessPrimary(690, Visitor.ClassName, Description = "Primary navigation access for Visitor records.")]
        public ACAccessNav<Visitor> AccessPrimary
        {
            get
            {
                if (_AccessPrimary == null && ACType != null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQueryByClass(null, PrimaryNavigationquery(), ACType.ACIdentifier);
                    _AccessPrimary = navACQueryDefinition.NewAccessNav<Visitor>(Visitor.ClassName, this);
                }
                return _AccessPrimary;
            }
        }

        /// <summary>
        /// Gets or sets the current visitor.
        /// </summary>
        /// <value>The current visitor.</value>
        [ACPropertyCurrent(600, Visitor.ClassName, Description = "The currently loaded visitor record which is displayed and edited in the detail form.")]
        public Visitor CurrentVisitor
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
                OnPropertyChanged("CurrentVisitor");
                OnPropertyChanged("VisitorVoucherList");
                OnPropertyChanged("CompanyList");
                OnPropertyChanged("CustomerCompanyAddressList");
                OnPropertyChanged("DeliveryCompanyAddressList");
            }
        }

        /// <summary>
        /// Gets the visitor list.
        /// </summary>
        /// <value>The visitor list.</value>
        [ACPropertyList(601, Visitor.ClassName, Description = "The result list of the visitor search.")]
        public IEnumerable<Visitor> VisitorList
        {
            get
            {
                if (AccessPrimary == null)
                    return null;
                return AccessPrimary.NavList;
            }
        }

        /// <summary>
        /// Gets or sets the selected visitor.
        /// </summary>
        /// <value>The selected visitor.</value>
        [ACPropertySelected(602, Visitor.ClassName, Description = "The visitor row currently selected in the visitor list.")]
        public Visitor SelectedVisitor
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
                OnPropertyChanged("SelectedVisitor");
            }
        }
        #endregion

        #region VisitorVoucher
        /// <summary>
        /// The _ access visitor voucher
        /// </summary>
        ACAccess<VisitorVoucher> _AccessVisitorVoucher;
        /// <summary>
        /// Gets the access visitor voucher.
        /// </summary>
        /// <value>The access visitor voucher.</value>
        [ACPropertyAccess(691, VisitorVoucher.ClassName, Description = "Access for the VisitorVoucher query of the current visitor.")]
        public ACAccess<VisitorVoucher> AccessVisitorVoucher
        {
            get
            {
                if (_AccessVisitorVoucher == null && ACType != null)
                {
                    ACQueryDefinition acQueryDefinition = AccessPrimary.NavACQueryDefinition.ACUrlCommand(Const.QueryPrefix + "VisitorVoucher") as ACQueryDefinition;
                    _AccessVisitorVoucher = acQueryDefinition.NewAccess<VisitorVoucher>(VisitorVoucher.ClassName, this);
                }
                return _AccessVisitorVoucher;
            }
        }


        /// <summary>
        /// The _ current visitor voucher
        /// </summary>
        VisitorVoucher _CurrentVisitorVoucher;
        /// <summary>
        /// Gets or sets the current visitor voucher.
        /// </summary>
        /// <value>The current visitor voucher.</value>
        [ACPropertyCurrent(603, VisitorVoucher.ClassName, Description = "The currently loaded visitor voucher of the current visitor.")]
        public VisitorVoucher CurrentVisitorVoucher
        {
            get
            {
                return _CurrentVisitorVoucher;
            }
            set
            {
                _CurrentVisitorVoucher = value;
                OnPropertyChanged("CurrentVisitorVoucher");
            }
        }

        /// <summary>
        /// Gets the visitor voucher list.
        /// </summary>
        /// <value>The visitor voucher list.</value>
        [ACPropertyList(604, VisitorVoucher.ClassName, Description = "The visitor vouchers of the current visitor.")]
        public IEnumerable<VisitorVoucher> VisitorVoucherList
        {
            get
            {
                if (CurrentVisitor == null)
                    return null;
                return CurrentVisitor.VisitorVoucher_Visitor.AsEnumerable();
            }
        }

        /// <summary>
        /// The _ selected visitor voucher
        /// </summary>
        VisitorVoucher _SelectedVisitorVoucher;
        /// <summary>
        /// Gets or sets the selected visitor voucher.
        /// </summary>
        /// <value>The selected visitor voucher.</value>
        [ACPropertySelected(605, VisitorVoucher.ClassName, Description = "The visitor voucher row currently selected in the voucher list.")]
        public VisitorVoucher SelectedVisitorVoucher
        {
            get
            {
                return _SelectedVisitorVoucher;
            }
            set
            {
                _SelectedVisitorVoucher = value;
                OnPropertyChanged("SelectedVisitorVoucher");
            }
        }
        #endregion

        #region Company
        /// <summary>
        /// Liste aller Unternehmen, die Lieferanten sind
        /// </summary>
        /// <value>The company list.</value>
        [ACPropertyList(606, Company.ClassName, Description = "All customer companies which can be selected as visited company.")]
        public IEnumerable<Company> CompanyList
        {
            get
            {
                return DatabaseApp.Company.Where( c => c.IsCustomer).OrderBy(c => c.CompanyName).ToList();
            }
        }

        /// <summary>
        /// Gets the customer company address list.
        /// </summary>
        /// <value>The customer company address list.</value>
        [ACPropertyList(607, "CustomerCompanyAddress", Description = "House addresses of the visited company.")]
        public IEnumerable<CompanyAddress> CustomerCompanyAddressList
        {
            get
            {
                if (CurrentVisitor == null || CurrentVisitor.VisitedCompany == null)
                    return null;
                if (!CurrentVisitor.VisitedCompany.CompanyAddress_Company_IsLoaded)
                    CurrentVisitor.VisitedCompany.CompanyAddress_Company.AutoLoad(CurrentVisitor.VisitedCompany.CompanyAddress_CompanyReference, CurrentVisitor);
                return CurrentVisitor.VisitedCompany.CompanyAddress_Company.Where(c => c.IsHouseCompanyAddress).OrderBy(c => c.Name1);
            }
        }

        /// <summary>
        /// Gets the delivery company address list.
        /// </summary>
        /// <value>The delivery company address list.</value>
        [ACPropertyList(608, "DeliveryCompanyAddress", Description = "Delivery addresses of the visited company.")]
        public IEnumerable<CompanyAddress> DeliveryCompanyAddressList
        {
            get
            {
                if (CurrentVisitor == null || CurrentVisitor.VisitedCompany == null)
                    return null;
                if (!CurrentVisitor.VisitedCompany.CompanyAddress_Company_IsLoaded)
                    CurrentVisitor.VisitedCompany.CompanyAddress_Company.AutoLoad(CurrentVisitor.VisitedCompany.CompanyAddress_CompanyReference, CurrentVisitor);
                return CurrentVisitor.VisitedCompany.CompanyAddress_Company.Where(c => c.IsDeliveryCompanyAddress).OrderBy(c => c.Name1);
            }
        }
        #endregion

        #region CompanyPerson
        #endregion

        #region VisitorCard
        /// <summary>
        /// The _ current assign visitor card
        /// </summary>
        MDVisitorCard _CurrentAssignVisitorCard;
        /// <summary>
        /// Gets or sets the current assign visitor card.
        /// </summary>
        /// <value>The current assign visitor card.</value>
        [ACPropertyCurrent(609, "AssignVisitorCard", "en{'Visitor Card'}de{'Besucherkarte'}", Description = "The visitor card selected in the assign card dialog which will be assigned to the current visitor.")]
        public MDVisitorCard CurrentAssignVisitorCard
        {
            get
            {
                return _CurrentAssignVisitorCard;
            }
            set
            {
                _CurrentAssignVisitorCard = value;
                OnPropertyChanged("_CurrentAssignVisitorCard");
            }
        }

        /// <summary>
        /// The _ assign visitor card list
        /// </summary>
        List<MDVisitorCard> _AssignVisitorCardList;
        /// <summary>
        /// Gets the assign visitor card list.
        /// </summary>
        /// <value>The assign visitor card list.</value>
        [ACPropertyList(610, "AssignVisitorCard", "en{'Visitor Card List'}de{'Besucherkartenliste'}", Description = "All visitor cards which are currently not assigned to a visitor.")]
        public IEnumerable<MDVisitorCard> AssignVisitorCardList
        {
            get
            {
                _AssignVisitorCardList = new List<MDVisitorCard>();
                foreach (var mdVisitorCard in DatabaseApp.MDVisitorCard)
                {
                    if (!mdVisitorCard.Visitor_MDVisitorCard.Any())
                    {
                        _AssignVisitorCardList.Add(mdVisitorCard);
                    }
                }
                return _AssignVisitorCardList;
            }
        }
        #endregion

        #region Visitor-Vehicle
        ACAccess<Facility> _AccessFacilityVehicle;
        /// <summary>
        /// Gets the access delivery note pos.
        /// </summary>
        /// <value>The access delivery note pos.</value>
        [ACPropertyAccess(692, "Vehicle", Description = "Access for the vehicle query (facilities of the vehicle type).")]
        public ACAccess<Facility> AccessFacilityVehicle
        {
            get
            {
                if (_AccessFacilityVehicle == null && ACType != null)
                {
                    ACQueryDefinition navACQueryDefinition = Root.Queries.CreateQuery(null, Const.QueryPrefix + "Facility", ACType.ACIdentifier);
                    bool rebuildACQueryDef = false;
                    short vehicle = (short)FacilityTypesEnum.Vehicle;
                    if (navACQueryDefinition.ACFilterColumns.Count <= 0)
                    {
                        rebuildACQueryDef = true;
                    }
                    else
                    {
                        int countFoundCorrect = 0;
                        foreach (ACFilterItem filterItem in navACQueryDefinition.ACFilterColumns)
                        {
                            if (filterItem.PropertyName == "MDFacilityType\\MDFacilityTypeIndex")
                            {
                                if (filterItem.SearchWord == vehicle.ToString() && filterItem.LogicalOperator == Global.LogicalOperators.equal)
                                    countFoundCorrect++;
                            }
                        }
                        if (countFoundCorrect < 1)
                            rebuildACQueryDef = true;
                    }
                    if (rebuildACQueryDef)
                    {
                        navACQueryDefinition.ACFilterColumns.Add(new ACFilterItem(Global.FilterTypes.filter, "MDFacilityType\\MDFacilityTypeIndex", Global.LogicalOperators.equal, Global.Operators.and, vehicle.ToString(), true));
                    }
                    _AccessFacilityVehicle = navACQueryDefinition.NewAccessNav<Facility>("Vehicle", this);
                }
                return _AccessFacilityVehicle;
            }
        }

        /// <summary>
        /// Gets the visitor voucher list.
        /// </summary>
        /// <value>The visitor voucher list.</value>
        [ACPropertyList(611, "Vehicle", Description = "The list of registered vehicles (facilities of the vehicle type).")]
        public IEnumerable<Facility> FacilityVehicleList
        {
            get
            {
                if (AccessFacilityVehicle == null)
                    return null;
                return AccessFacilityVehicle.NavList;
            }
        }



        #endregion

        #region BSO->ACMethod

        #region Visitor
        /// <summary>
        /// Saves this instance.
        /// </summary>
        [ACMethodCommand(Visitor.ClassName, "en{'Save'}de{'Speichern'}", (short)MISort.Save, false, Global.ACKinds.MSMethodPrePost, Description =
                         "Saves the changes of the current visitor in the database.")]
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
        [ACMethodCommand(Visitor.ClassName, "en{'Undo'}de{'Nicht speichern'}", (short)MISort.UndoSave, false, Global.ACKinds.MSMethodPrePost, Description =
                         "Discards unsaved changes of the current visitor.")]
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
        [ACMethodInteraction(Visitor.ClassName, "en{'Load'}de{'Laden'}", (short)MISort.Load, false, "SelectedVisitor", Global.ACKinds.MSMethodPrePost, Description =
                         "Reloads the selected visitor with fresh database data if another user has made changes in the background.")]
        public void Load(bool requery = false)
        {
            if (!PreExecute("Load"))
                return;
            LoadEntity<Visitor>(requery, () => SelectedVisitor, () => CurrentVisitor, c => CurrentVisitor = c,
                        DatabaseApp.Visitor
                        .Where(c => c.VisitorID == SelectedVisitor.VisitorID));
            PostExecute("Load");
        }

        /// <summary>
        /// Determines whether [is enabled load].
        /// </summary>
        /// <returns><c>true</c> if [is enabled load]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledLoad()
        {
            return SelectedVisitor != null;
        }

        /// <summary>
        /// News this instance.
        /// </summary>
        [ACMethodInteraction(Visitor.ClassName, Const.New, (short)MISort.New, true, "SelectedVisitor", Global.ACKinds.MSMethodPrePost, Description =
                         "Creates a new visitor record with a new visitor number and assigns it to the CurrentVisitor property.")]
        public void New()
        {
            if (!PreExecute("New")) return;
            string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(Visitor), Visitor.NoColumnName, Visitor.FormatNewNo, this);
            CurrentVisitor = Visitor.NewACObject(DatabaseApp, null, secondaryKey);
            DatabaseApp.Visitor.Add(CurrentVisitor);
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
        [ACMethodInteraction(Visitor.ClassName, Const.Delete, (short)MISort.Delete, true, "CurrentVisitor", Global.ACKinds.MSMethodPrePost, Description =
                         "Deletes the current visitor provided there are no foreign key relationships from other tables.")]
        public void Delete()
        {
            if (!PreExecute("Delete"))
                return;
            if (AccessPrimary == null)
                return;
            Msg msg = CurrentVisitor.DeleteACObject(DatabaseApp, true);
            if (msg != null)
            {
                Messages.MsgAsync(msg);
                return;
            }
            AccessPrimary.NavList.Remove(CurrentVisitor);
            SelectedVisitor = AccessPrimary.NavList.FirstOrDefault();
            Load();
            PostExecute("Delete");
        }

        /// <summary>
        /// Determines whether [is enabled delete].
        /// </summary>
        /// <returns><c>true</c> if [is enabled delete]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledDelete()
        {
            return true;
        }

        /// <summary>
        /// Searches this instance.
        /// </summary>
        [ACMethodCommand(Visitor.ClassName, "en{'Search'}de{'Suchen'}", (short)MISort.Search, Description =
                         "Executes the visitor search and refreshes the visitor list and the vehicle list.")]
        public void Search()
        {
            if (AccessPrimary == null)
                return;
            AccessPrimary.NavSearch(DatabaseApp);
            if (AccessFacilityVehicle != null)
                AccessFacilityVehicle.NavSearch(DatabaseApp);
            OnPropertyChanged("VisitorList");
            OnPropertyChanged("FacilityVehicleList");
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
            if (acAccess == _AccessVisitorVoucher)
            {
                _AccessVisitorVoucher.NavSearch(this.DatabaseApp);
                OnPropertyChanged("VisitorVoucherList");
                return true;
            }
            else if (acAccess == _AccessFacilityVehicle)
            {
                _AccessFacilityVehicle.NavSearch(this.DatabaseApp);
                OnPropertyChanged("FacilityVehicleList");
                return true;
            }
            return base.ExecuteNavSearch(acAccess);
        }

        #endregion

        #region VisitorVoucher
        /// <summary>
        /// Loads the visitor voucher.
        /// </summary>
        [ACMethodInteraction(VisitorVoucher.ClassName, "en{'Load Position'}de{'Position laden'}", (short)MISort.Load, false, "SelectedVisitorVoucher", Global.ACKinds.MSMethodPrePost, Description =
                         "Loads the selected visitor voucher of the current visitor into the CurrentVisitorVoucher property.")]
        public void LoadVisitorVoucher()
        {
            if (!IsEnabledLoadVisitorVoucher())
                return;
            if (!PreExecute("LoadVisitorVoucher")) return;
            // Laden des aktuell selektierten VisitorVoucher 
            CurrentVisitorVoucher = CurrentVisitor.VisitorVoucher_Visitor.Where(c => c.VisitorVoucherID == SelectedVisitorVoucher.VisitorVoucherID).FirstOrDefault();
            PostExecute("LoadVisitorVoucher");
        }

        /// <summary>
        /// Determines whether [is enabled load visitor voucher].
        /// </summary>
        /// <returns><c>true</c> if [is enabled load visitor voucher]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledLoadVisitorVoucher()
        {
            return SelectedVisitorVoucher != null && CurrentVisitor != null;
        }
        #endregion

        #region VisitorCard
        /// <summary>
        /// Assigns the visitor card.
        /// </summary>
        [ACMethodCommand(Visitor.ClassName, "en{'Assign Card'}de{'Karte zuordnen'}", (short)600, Description =
                         "Opens the dialog for assigning a free visitor card to the current visitor.")]
        public async Task AssignVisitorCard()
        {
            if (!PreExecute("AssignVisitorCard")) return;

            await ShowDialogAsync(this, "AssignVisitorCard");

            PostExecute("AssignVisitorCard");
        }

        /// <summary>
        /// Determines whether [is enabled assign visitor card].
        /// </summary>
        /// <returns><c>true</c> if [is enabled assign visitor card]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledAssignVisitorCard()
        {
            if (CurrentVisitor == null || CurrentVisitor.MDVisitorCard == null)
                return false;
            return true;
        }

        /// <summary>
        /// Assigns the visitor card OK.
        /// </summary>
        [ACMethodCommand("NewACClass", Const.Ok, (short)MISort.Okay, Description =
                         "Confirms the assign card dialog and assigns the selected visitor card to the current visitor.")]
        public void AssignVisitorCardOK()
        {
            CloseTopDialog();
            CurrentVisitor.MDVisitorCard = CurrentAssignVisitorCard;
            CurrentAssignVisitorCard = null;
            OnPropertyChanged("CurrentProjectItemRoot");
        }

        /// <summary>
        /// Determines whether [is enabled assign visitor card OK].
        /// </summary>
        /// <returns><c>true</c> if [is enabled assign visitor card OK]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledAssignVisitorCardOK()
        {
            if (CurrentAssignVisitorCard == null)
                return false;
            return true;
        }

        /// <summary>
        /// Assigns the visitor card cancel.
        /// </summary>
        [ACMethodCommand("NewACClass", Const.Cancel, (short)MISort.Cancel, Description =
                         "Cancels the assign card dialog without assigning a visitor card.")]
        public void AssignVisitorCardCancel()
        {
            CloseTopDialog();
            CurrentAssignVisitorCard = null;
        }


        /// <summary>
        /// Unassigns the visitor card.
        /// </summary>
        [ACMethodCommand(Visitor.ClassName, "en{'Unassign Card'}de{'Karte freigeben'}", (short)601, Description =
                         "Releases the visitor card assigned to the current visitor and saves the change immediately.")]
        public void UnassignVisitorCard()
        {
            if (!PreExecute("UnassignVisitorCard")) return;

            CurrentVisitor.MDVisitorCard = null;
            ACSaveChanges();

            PostExecute("UnassignVisitorCard");
        }

        /// <summary>
        /// Determines whether [is enabled unassign visitor card].
        /// </summary>
        /// <returns><c>true</c> if [is enabled unassign visitor card]; otherwise, <c>false</c>.</returns>
        public bool IsEnabledUnassignVisitorCard()
        {
            if (CurrentVisitor == null || CurrentVisitor.MDVisitorCard == null)
                return false;
            if (DatabaseApp.IsChanged)
                return false;
            return true;
        }
        #endregion

        #region Dialog New DeliveryNote
        public VBDialogResult DialogResult { get; set; }

        [ACMethodInfo("Dialog", "en{'New Visitor'}de{'Neuer Besucher'}", (short)MISort.QueryPrintDlg, Description =
                         "Opens the visitor dialog for a quick registration: creates a new visitor, shows the dialog and returns the result.")]
        public async Task<VBDialogResult> ShowDialogNewVisitor()
        {
            New();
            await ShowDialogAsync(this, "VisitorDialog");
            await this.ParentACComponent.StopComponent(this);
            return DialogResult;
        }

        [ACMethodCommand("Dialog", Const.Ok, (short)MISort.Okay, Description =
                         "Confirms the visitor dialog and returns the new visitor to the caller.")]
        public void DialogOK()
        {
            DialogResult = new VBDialogResult();
            DialogResult.SelectedCommand = eMsgButton.OK;
            DialogResult.ReturnValue = CurrentVisitor;
            CloseTopDialog();
        }

        [ACMethodCommand("Dialog", Const.Cancel, (short)MISort.Cancel, Description =
                         "Cancels the visitor dialog and deletes the newly created visitor.")]
        public void DialogCancel()
        {
            Delete();
            DialogResult = new VBDialogResult();
            DialogResult.SelectedCommand = eMsgButton.Cancel;
            CloseTopDialog();
        }
        #endregion

        #endregion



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
                case nameof(LoadVisitorVoucher):
                    LoadVisitorVoucher();
                    return true;
                case nameof(IsEnabledLoadVisitorVoucher):
                    result = IsEnabledLoadVisitorVoucher();
                    return true;
                case nameof(AssignVisitorCard):
                    result = AssignVisitorCard();
                    return true;
                case nameof(IsEnabledAssignVisitorCard):
                    result = IsEnabledAssignVisitorCard();
                    return true;
                case nameof(AssignVisitorCardOK):
                    AssignVisitorCardOK();
                    return true;
                case nameof(IsEnabledAssignVisitorCardOK):
                    result = IsEnabledAssignVisitorCardOK();
                    return true;
                case nameof(AssignVisitorCardCancel):
                    AssignVisitorCardCancel();
                    return true;
                case nameof(UnassignVisitorCard):
                    UnassignVisitorCard();
                    return true;
                case nameof(IsEnabledUnassignVisitorCard):
                    result = IsEnabledUnassignVisitorCard();
                    return true;
                case nameof(ShowDialogNewVisitor):
                    result = ShowDialogNewVisitor();
                    return true;
                case nameof(DialogOK):
                    DialogOK();
                    return true;
                case nameof(DialogCancel):
                    DialogCancel();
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
                    return new string[] { nameof(ACState), nameof(SelectedVisitor) };
                #endregion

                #region Delete
                case nameof(Delete):
                case nameof(IsEnabledDelete):
                    return new string[] { nameof(CurrentVisitor) };
                #endregion

                #region VisitorVoucher
                case nameof(LoadVisitorVoucher):
                case nameof(IsEnabledLoadVisitorVoucher):
                    return new string[] { nameof(CurrentVisitor) };
                #endregion

                #region Visitor Card
                case nameof(AssignVisitorCard):
                case nameof(IsEnabledAssignVisitorCard):
                    return new string[] { nameof(CurrentVisitor), nameof(CurrentAssignVisitorCard) };
                case nameof(AssignVisitorCardOK):
                    return new string[] { nameof(InitState) };
                case nameof(IsEnabledAssignVisitorCardOK):
                    return new string[] { nameof(CurrentAssignVisitorCard) };
                case nameof(AssignVisitorCardCancel):
                    return new string[] { nameof(InitState) };
                case nameof(UnassignVisitorCard):
                case nameof(IsEnabledUnassignVisitorCard):
                    return new string[] { nameof(CurrentVisitor), nameof(CurrentAssignVisitorCard) };
                #endregion

                #region Dialog
                case nameof(ShowDialogNewVisitor):
                    return new string[] { nameof(InitState) };
                case nameof(DialogOK):
                    return new string[] { nameof(InitState) };
                case nameof(DialogCancel):
                    return new string[] { nameof(InitState) };
                #endregion
            }
            return base.GetPropsToObserveForIsEnabled(acMethodName);
        }

        #endregion


    }
}
