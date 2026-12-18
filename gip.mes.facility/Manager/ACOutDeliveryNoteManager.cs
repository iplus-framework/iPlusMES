// Copyright (c) 2024, gipSoft d.o.o.
// Licensed under the GNU GPLv3 License. See LICENSE file in the project root for full license information.
using System;
using System.Collections.Generic;
using System.Linq;
using gip.mes.datamodel;
using gip.core.datamodel;
using gip.core.autocomponent;
using Microsoft.EntityFrameworkCore;

namespace gip.mes.facility
{
    [ACClassInfo(Const.PackName_VarioSales, "", Global.ACKinds.TPARole, Global.ACStorableTypes.NotStorable, false, false)]
    public partial class ACOutDeliveryNoteManager : PARole
    {
        #region c´tors
        public ACOutDeliveryNoteManager(gip.core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
            : base(acType, content, parentACObject, parameter, acIdentifier)
        {
            _UseScryberReports = new ACPropertyConfigValue<bool?>(this, nameof(UseScryberReports), null);
        }
        #endregion

        #region Config
        private ACPropertyConfigValue<bool?> _UseScryberReports;
        [ACPropertyConfig("en{'Use Scryber/HTML reports'}de{'Scryber/HTML Berichte verwenden'}", DefaultValue = null)]
        public bool? UseScryberReports
        {
            get
            {
                return _UseScryberReports.ValueT;
            }
            set
            {
                _UseScryberReports.ValueT = value;
            }
        }
        #endregion

        #region PrecompiledQueries
        static readonly Func<DatabaseApp, IEnumerable<MDDelivPosState>> s_cQry_CompletelyAssigned =
        EF.CompileQuery<DatabaseApp, IEnumerable<MDDelivPosState>>(
            (ctx) => from c in ctx.MDDelivPosState where c.MDDelivPosStateIndex == (Int16)MDDelivPosState.DelivPosStates.CompletelyAssigned select c
        );

        static readonly Func<DatabaseApp, IEnumerable<MDDelivPosState>> s_cQry_SubsetAssigned =
        EF.CompileQuery<DatabaseApp, IEnumerable<MDDelivPosState>>(
            (ctx) => from c in ctx.MDDelivPosState where c.MDDelivPosStateIndex == (Int16)MDDelivPosState.DelivPosStates.SubsetAssigned select c
        );

        static readonly Func<DatabaseApp, IEnumerable<MDDelivPosState>> s_cQry_NotPlanned =
        EF.CompileQuery<DatabaseApp, IEnumerable<MDDelivPosState>>(
            (ctx) => from c in ctx.MDDelivPosState where c.MDDelivPosStateIndex == (Int16)MDDelivPosState.DelivPosStates.NotPlanned select c
        );

        static readonly Func<DatabaseApp, IEnumerable<MDOutOrderPosState>> s_cQry_OutOrderInProcess =
        EF.CompileQuery<DatabaseApp, IEnumerable<MDOutOrderPosState>>(
            (ctx) => from c in ctx.MDOutOrderPosState where c.MDOutOrderPosStateIndex == (Int16)MDOutOrderPosState.OutOrderPosStates.InProcess select c
        );

        static readonly Func<DatabaseApp, IEnumerable<MDOutOrderPosState>> s_cQry_OutOrderCompleted =
        EF.CompileQuery<DatabaseApp, IEnumerable<MDOutOrderPosState>>(
            (ctx) => from c in ctx.MDOutOrderPosState where c.MDOutOrderPosStateIndex == (Int16)MDOutOrderPosState.OutOrderPosStates.Completed select c
        );
        #endregion

        #region Properties
        ACMethodBooking _BookParamOutwardMovementClone;
        public ACMethodBooking BookParamOutwardMovementClone(ACComponent facilityManager, DatabaseApp dbApp)
        {
            if (_BookParamOutwardMovementClone != null)
                return _BookParamOutwardMovementClone;
            _BookParamOutwardMovementClone = facilityManager.ACUrlACTypeSignature("!" + GlobalApp.FBT_OutOrderPosOutwardMovement.ToString(), gip.core.datamodel.Database.GlobalDatabase) as ACMethodBooking; // Immer Globalen context um Deadlock zu vermeiden 
            return _BookParamOutwardMovementClone;
        }

        ACMethodBooking _BookParamOutCancelClone;
        public ACMethodBooking BookParamOutCancelClone(ACComponent facilityManager, DatabaseApp dbApp)
        {
            if (_BookParamOutCancelClone != null)
                return _BookParamOutCancelClone;
            _BookParamOutCancelClone = facilityManager.ACUrlACTypeSignature("!" + GlobalApp.FBT_OutOrderPosCancel.ToString(), gip.core.datamodel.Database.GlobalDatabase) as ACMethodBooking; // Immer Globalen context um Deadlock zu vermeiden 
            return _BookParamOutCancelClone;
        }
        #endregion

        #region static Methods
        public const string C_DefaultServiceACIdentifier = "OutDeliveryNoteManager";

        /// <summary>
        /// Default FlowDocument (WPF/XAML) template string.
        /// </summary>
        public const string DefaultFlowDocumentTemplate = "<?xml version=\"1.0\" encoding=\"utf-8\"?><FlowDocument PageWidth=\"816\" PageHeight=\"1056\" PagePadding=\"96,96,96,96\" AllowDrop=\"True\" NumberSubstitution.CultureSource=\"User\" xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"></FlowDocument>";

        /// <summary>
        /// Default Scryber (HTML/PDF) template string.
        /// </summary>
        public const string DefaultScryberHtmlTemplate = "<!doctype html>\n"
            + "<html xmlns=\"http://www.w3.org/1999/xhtml\">\n"
            + "<head>\n"
            + "  <meta charset=\"utf-8\" />\n"
            + "  <title>New Scryber Report</title>\n"
            + "  <style>body { font-family: Helvetica, Arial, sans-serif; font-size: 11pt; margin: 24pt; } h1 { margin: 0 0 12pt 0; } p { margin: 4pt 0; color: #333; }</style>\n"
            + "</head>\n"
            + "<body>\n"
            + "  <p>...</p>\n"
            + "</body>\n"
            + "</html>";

        /// <summary>
        /// Determines whether to use Scryber/HTML reports based on the configuration or UI type.
        /// If UseScryberReports is explicitly set on the manager, that value is used.
        /// Otherwise, falls back to Database.Root.IsAvaloniaUI.
        /// </summary>
        public bool ShouldUseScryberReports()
        {
            if (UseScryberReports.HasValue == true)
                return UseScryberReports.Value;
            return gip.core.datamodel.Database.Root.IsAvaloniaUI;
        }

        /// <summary>
        /// Ensures the given XML design template matches the current configuration.
        /// If the config says to use Scryber but the template is FlowDocument (or vice versa),
        /// replaces it with the correct default template.
        /// </summary>
        public string EnsureCorrectTemplate(string currentTemplate)
        {
            if (string.IsNullOrEmpty(currentTemplate))
                return GetDefaultTemplate();

            bool wantScryber = ShouldUseScryberReports();
            bool isScryber = gip.core.reporthandler.ScryberReportEngine.IsScryberTemplate(currentTemplate);

            if (wantScryber && !isScryber)
                return DefaultScryberHtmlTemplate;
            if (!wantScryber && isScryber)
                return DefaultFlowDocumentTemplate;
            return currentTemplate;
        }

        /// <summary>
        /// Returns the appropriate default template based on the configuration or UI type.
        /// </summary>
        public string GetDefaultTemplate()
        {
            return ShouldUseScryberReports()
                ? DefaultScryberHtmlTemplate
                : DefaultFlowDocumentTemplate;
        }

        public static ACOutDeliveryNoteManager GetServiceInstance(ACComponent requester)
        {
            return GetServiceInstance<ACOutDeliveryNoteManager>(requester, C_DefaultServiceACIdentifier, CreationBehaviour.OnlyLocal);
        }

        public static ACRef<ACOutDeliveryNoteManager> ACRefToServiceInstance(ACComponent requester)
        {
            ACOutDeliveryNoteManager serviceInstance = GetServiceInstance(requester) as ACOutDeliveryNoteManager;
            if (serviceInstance != null)
                return new ACRef<ACOutDeliveryNoteManager>(serviceInstance, requester);
            return null;
        }
        #endregion

        #region Public Methods

        #region Contract Assignment
        [ACMethodInfo("", "en{'Assign'}de{'Zuordnen'}", 9999, true, Global.ACKinds.MSMethodPrePost)]
        public virtual Msg AssignContractOutOrderPos(OutOrderPos currentOutOrderPos, OutOrder currentContract, Nullable<double> enteredPartialQuantity, DatabaseApp dbApp, ACComponent facilityManager, List<object> resultNewEntities)
        {
            if (currentOutOrderPos == null || currentContract == null)
            {
                throw new ArgumentNullException(Root.Environment.TranslateMessage(this, "Error50009"));
            }

            var queryDelivStateAssigned = s_cQry_CompletelyAssigned.Invoke(dbApp);
            if (!queryDelivStateAssigned.Any())
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "AssignContractOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Error50007")
                };
            }

            var queryDelivStateSubsetAssigned = s_cQry_SubsetAssigned.Invoke(dbApp);
            if (!queryDelivStateSubsetAssigned.Any())
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "AssignContractOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Error50007")
                };
            }


            // 1. Erzeuge Unterposition
            currentOutOrderPos.AutoRefresh(dbApp);
            OutOrderPos childOutOrderPos = OutOrderPos.NewACObject(dbApp, currentOutOrderPos);
            childOutOrderPos.OutOrder = currentContract;
            childOutOrderPos.MaterialPosType = GlobalApp.MaterialPosTypes.InwardPart;
            var queryOutOrderPosState = s_cQry_OutOrderInProcess.Invoke(dbApp);
            if (!queryOutOrderPosState.Any())
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "AssignContractOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Error50007")
                };
            }
            childOutOrderPos.MDOutOrderPosState = queryOutOrderPosState.FirstOrDefault();
            resultNewEntities.Add(childOutOrderPos);

            // 2. Rufe Teilmenge ab
            double partialQuantityUOM = 0;
            if (enteredPartialQuantity.HasValue)
            {
                partialQuantityUOM = currentOutOrderPos.Material.ConvertToBaseQuantity(enteredPartialQuantity.Value, currentOutOrderPos.MDUnit);
                if ((currentOutOrderPos.RemainingCallQuantityUOM + 0.000001) < partialQuantityUOM
                    || currentOutOrderPos.MDDelivPosState.DelivPosState == MDDelivPosState.DelivPosStates.CompletelyAssigned
                    || currentOutOrderPos.MDDelivPosState.DelivPosState == MDDelivPosState.DelivPosStates.Delivered)
                {
                    return new Msg
                    {
                        Source = GetACUrl(),
                        MessageLevel = eMsgLevel.Info,
                        ACIdentifier = "AssignContractOutOrderPos(0)",
                        Message = Root.Environment.TranslateMessage(this, "Warning50000", enteredPartialQuantity.Value, currentOutOrderPos.MDUnit.MDUnitName, currentOutOrderPos.RemainingCallQuantity, currentOutOrderPos.MDUnit.MDUnitName)
                    };
                }
                currentOutOrderPos.CalledUpQuantityUOM += partialQuantityUOM;
                if (Math.Abs(currentOutOrderPos.RemainingCallQuantityUOM - 0) <= Double.Epsilon)
                    currentOutOrderPos.MDDelivPosState = queryDelivStateAssigned.First();
                else
                    currentOutOrderPos.MDDelivPosState = queryDelivStateSubsetAssigned.First();
            }
            else
            {
                partialQuantityUOM = currentOutOrderPos.RemainingCallQuantityUOM;
                currentOutOrderPos.CalledUpQuantityUOM = currentOutOrderPos.TargetQuantityUOM;
                currentOutOrderPos.MDDelivPosState = queryDelivStateAssigned.First();
            }
            childOutOrderPos.TargetQuantityUOM = partialQuantityUOM;

            return null;
        }


        [ACMethodInfo("", "en{'Remove'}de{'Entfernen'}", 9999, true, Global.ACKinds.MSMethodPrePost)]
        public virtual Msg UnassignContractOutOrderPos(OutOrderPos currentReleasePos, DatabaseApp dbApp)
        {
            if (currentReleasePos == null || currentReleasePos.OutOrderPos1_ParentOutOrderPos == null)
            {
                throw new ArgumentNullException(Root.Environment.TranslateMessage(this, "Error50008"));
            }

            var queryDelivStateNotPlanned = s_cQry_NotPlanned.Invoke(dbApp);
            if (!queryDelivStateNotPlanned.Any())
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "UnassignContractOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Error50007")
                };
            }

            var queryDelivStateSubsetAssigned = s_cQry_SubsetAssigned.Invoke(dbApp);
            if (!queryDelivStateSubsetAssigned.Any())
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "UnassignContractOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Error50007")
                };
            }

            if (currentReleasePos.FacilityBooking_OutOrderPos.Any())
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "UnassignContractOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Error50010")
                };
            }

            // 1. Hole Parent-Bestellposition aus Bestellung un korrigiere Abgerufene teilmenge
            OutOrderPos parentOutOrderPos = currentReleasePos.OutOrderPos1_ParentOutOrderPos;
            parentOutOrderPos.AutoRefresh(dbApp);
            currentReleasePos.AutoRefresh(dbApp);
            parentOutOrderPos.CalledUpQuantityUOM -= currentReleasePos.TargetQuantityUOM;

            // 2. Lösche Unter-Bestellposition
            // aagincic note: Autoload of parentOutOrder pos was changed state of OutOrderPos from Deleted to Unmodified
            parentOutOrderPos.OutOrderPos_ParentOutOrderPos.AutoLoad(parentOutOrderPos.OutOrderPos_ParentOutOrderPosReference, parentOutOrderPos);
            currentReleasePos.DeleteACObject(dbApp, false);

            // 3. Korrigiere Status der Parent-Bestellposition
            var queryChildsSubPos = parentOutOrderPos.OutOrderPos_ParentOutOrderPos.Where(c => c.EntityState != EntityState.Deleted);
            if (!queryChildsSubPos.Any())
            {
                parentOutOrderPos.MDDelivPosState = queryDelivStateNotPlanned.First();
                if (Math.Abs(parentOutOrderPos.CalledUpQuantityUOM - 0) > Double.Epsilon)
                    parentOutOrderPos.CalledUpQuantityUOM = 0;
            }
            else
            {
                parentOutOrderPos.MDDelivPosState = queryDelivStateSubsetAssigned.First();
            }

            return null;
        }
        #endregion

        #region Delivery-Note

        #region DeliveryNote -> Public methods

        [ACMethodInfo("", "en{'Assign'}de{'Zuordnen'}", 9999, true, Global.ACKinds.MSMethodPrePost)]
        public Msg AssignOutOrderPos(OutOrderPos currentOutOrderPos, DeliveryNote currentDeliveryNote, Nullable<double> enteredPartialQuantity, DatabaseApp dbApp, ACComponent facilityManager, List<object> resultNewEntities)
        {
            if (!PreExecute("AssignOutOrderPos"))
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "AssignOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Info50002")
                };
            }

            if (currentOutOrderPos == null || currentDeliveryNote == null)
            {
                throw new ArgumentNullException(Root.Environment.TranslateMessage(this, "Error50009"));
            }

            var queryDelivStateAssigned = s_cQry_CompletelyAssigned.Invoke(dbApp);
            if (!queryDelivStateAssigned.Any())
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "AssignOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Error50007")
                };
            }

            var queryDelivStateSubsetAssigned = s_cQry_SubsetAssigned.Invoke(dbApp);
            if (!queryDelivStateSubsetAssigned.Any())
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "AssignOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Error50007")
                };
            }


            // 1. Erzeuge Unterposition
            currentOutOrderPos.AutoRefresh(dbApp);
            OutOrderPos childOutOrderPos = OutOrderPos.NewACObject(dbApp, currentOutOrderPos);
            childOutOrderPos.MaterialPosType = GlobalApp.MaterialPosTypes.OutwardPart;
            var queryOutOrderPosState = s_cQry_OutOrderInProcess.Invoke(dbApp);
            if (!queryOutOrderPosState.Any())
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "AssignOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Error50007")
                };
            }
            resultNewEntities.Add(childOutOrderPos);

            // 2. Rufe Teilmenge ab
            double partialQuantityUOM = 0;
            if (enteredPartialQuantity.HasValue)
            {
                partialQuantityUOM = currentOutOrderPos.Material.ConvertToBaseQuantity(enteredPartialQuantity.Value, currentOutOrderPos.MDUnit);
                if ((currentOutOrderPos.RemainingCallQuantityUOM + 0.000001) < partialQuantityUOM
                    || currentOutOrderPos.MDDelivPosState.DelivPosState == MDDelivPosState.DelivPosStates.CompletelyAssigned
                    || currentOutOrderPos.MDDelivPosState.DelivPosState == MDDelivPosState.DelivPosStates.Delivered)
                {
                    return new Msg
                    {
                        Source = GetACUrl(),
                        MessageLevel = eMsgLevel.Info,
                        ACIdentifier = "AssignOutOrderPos(0)",
                        Message = Root.Environment.TranslateMessage(this, "Warning50000", enteredPartialQuantity.Value, currentOutOrderPos.MDUnit.MDUnitName, currentOutOrderPos.RemainingCallQuantity, currentOutOrderPos.MDUnit.MDUnitName)
                    };
                }
                currentOutOrderPos.CalledUpQuantityUOM += partialQuantityUOM;
                if (Math.Abs(currentOutOrderPos.RemainingCallQuantityUOM - 0) <= Double.Epsilon)
                    currentOutOrderPos.MDDelivPosState = queryDelivStateAssigned.First();
                else
                    currentOutOrderPos.MDDelivPosState = queryDelivStateSubsetAssigned.First();
            }
            else
            {
                partialQuantityUOM = currentOutOrderPos.RemainingCallQuantityUOM;
                currentOutOrderPos.CalledUpQuantityUOM = currentOutOrderPos.TargetQuantityUOM;
                currentOutOrderPos.MDDelivPosState = queryDelivStateAssigned.First();
            }
            childOutOrderPos.TargetQuantityUOM = partialQuantityUOM;

            // 3. Erzeuge Lieferscheinposition und weise Unterposition zu
            Msg subMsg = NewDeliveryNotePos(childOutOrderPos, currentDeliveryNote, dbApp, resultNewEntities);

            DeliveryNotePos newDeliveryNotePos = resultNewEntities.Where(c => c is DeliveryNotePos).FirstOrDefault() as DeliveryNotePos;
            if (newDeliveryNotePos == null)
                return subMsg;

            // 4. Erzeuge Buchungsparameter im Vorfeld
            if (facilityManager != null)
                NewFacilityPreBooking(facilityManager, dbApp, newDeliveryNotePos);

            PostExecute("AssignOutOrderPos");
            return null;
        }

        [ACMethodInfo("", "en{'New deliverynote line'}de{'Neue Lieferscheinposition'}", 9999, true, Global.ACKinds.MSMethodPrePost)]
        public Msg NewDeliveryNotePos(OutOrderPos childOutOrderPos, DeliveryNote currentDeliveryNote, DatabaseApp dbApp, List<object> resultNewEntities)
        {
            DeliveryNotePos newDeliveryNotePos = null;
            if (!PreExecute("NewDeliveryNotePos"))
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "AssignOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Info50002")
                };
            }

            if (childOutOrderPos == null || currentDeliveryNote == null)
            {
                throw new ArgumentNullException(Root.Environment.TranslateMessage(this, "Error50009"));
            }

            newDeliveryNotePos = DeliveryNotePos.NewACObject(dbApp, currentDeliveryNote);
            newDeliveryNotePos.OutOrderPos = childOutOrderPos;
            newDeliveryNotePos.Comment = childOutOrderPos.Comment;
            if (String.IsNullOrEmpty(currentDeliveryNote.Comment))
                currentDeliveryNote.Comment = childOutOrderPos.OutOrder.Comment;
            currentDeliveryNote.DeliveryNotePos_DeliveryNote.Add(newDeliveryNotePos);
            resultNewEntities.Add(newDeliveryNotePos);
            PostExecute("NewDeliveryNotePos");
            return null;
        }

        [ACMethodInfo("", "en{'Remove'}de{'Entfernen'}", 9999, true, Global.ACKinds.MSMethodPrePost)]
        public Msg UnassignOutOrderPos(DeliveryNotePos currentDeliveryNotePos, DatabaseApp dbApp)
        {
            if (!PreExecute("UnassignOutOrderPos"))
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "UnassignOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Info50002")
                };
            }

            if (currentDeliveryNotePos == null || currentDeliveryNotePos.OutOrderPos == null || currentDeliveryNotePos.OutOrderPos.OutOrderPos1_ParentOutOrderPos == null)
            {
                throw new ArgumentNullException(Root.Environment.TranslateMessage(this, "Error50008"));
            }

            var queryDelivStateNotPlanned = s_cQry_NotPlanned.Invoke(dbApp);
            if (!queryDelivStateNotPlanned.Any())
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "UnassignOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Error50007")
                };
            }

            var queryDelivStateSubsetAssigned = s_cQry_SubsetAssigned.Invoke(dbApp);
            if (!queryDelivStateSubsetAssigned.Any())
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "UnassignOutOrderPos(0)",
                    Message = Root.Environment.TranslateMessage(this, "Error50007")
                };
            }

            // 1. Hole Parent-Bestellposition aus Bestellung un korrigiere Abgerufene teilmenge
            OutOrderPos parentOutOrderPos = currentDeliveryNotePos.OutOrderPos.OutOrderPos1_ParentOutOrderPos;
            parentOutOrderPos.AutoRefresh(dbApp);
            currentDeliveryNotePos.OutOrderPos.AutoRefresh(dbApp);
            parentOutOrderPos.CalledUpQuantityUOM -= currentDeliveryNotePos.OutOrderPos.TargetQuantityUOM;

            // 2. Lösche Unter-Bestellposition
            currentDeliveryNotePos.OutOrderPos.DeleteACObject(dbApp, true);
            currentDeliveryNotePos.OutOrderPos = null;

            // 3. Korrigiere Status der Parent-Bestellposition
            parentOutOrderPos.OutOrderPos_ParentOutOrderPos.AutoLoad(parentOutOrderPos.OutOrderPos_ParentOutOrderPosReference, parentOutOrderPos);
            var queryChildsSubPos = parentOutOrderPos.OutOrderPos_ParentOutOrderPos.Where(c => c.EntityState != EntityState.Deleted);
            if (!queryChildsSubPos.Any())
            {
                parentOutOrderPos.MDDelivPosState = queryDelivStateNotPlanned.First();
                if (Math.Abs(parentOutOrderPos.CalledUpQuantityUOM - 0) > Double.Epsilon)
                    parentOutOrderPos.CalledUpQuantityUOM = 0;
            }
            else
            {
                parentOutOrderPos.MDDelivPosState = queryDelivStateSubsetAssigned.First();
            }

            // Lösche Lieferscheinposition
            currentDeliveryNotePos.DeleteACObject(dbApp, true);

            PostExecute("UnassignOutOrderPos");
            return null;
        }


        #endregion

        #region Delivery-Note -> Helper methods
        public FacilityPreBooking NewFacilityPreBooking(ACComponent facilityManager, DatabaseApp dbApp, DeliveryNotePos deliveryNotePos)
        {
            ACMethodBooking acMethodClone = BookParamOutwardMovementClone(facilityManager, dbApp);
            deliveryNotePos.OutOrderPos.AutoRefresh(dbApp);
            string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(FacilityPreBooking), FacilityPreBooking.NoColumnName, FacilityPreBooking.FormatNewNo, this);
            FacilityPreBooking facilityPreBooking = FacilityPreBooking.NewACObject(dbApp, deliveryNotePos.OutOrderPos, secondaryKey);
            ACMethodBooking acMethodBooking = acMethodClone.Clone() as ACMethodBooking;
            //acMethodBooking.OutwardQuantity = deliveryNotePos.OutOrderPos.TargetQuantityUOM;
            double quantityUOM = deliveryNotePos.OutOrderPos.TargetQuantityUOM - deliveryNotePos.OutOrderPos.PreBookingOutwardQuantityUOM() - deliveryNotePos.OutOrderPos.ActualQuantityUOM;
            if (deliveryNotePos.OutOrderPos.MDUnit != null)
            {
                acMethodBooking.OutwardQuantity = deliveryNotePos.OutOrderPos.Material.ConvertQuantity(quantityUOM, deliveryNotePos.OutOrderPos.Material.BaseMDUnit, deliveryNotePos.OutOrderPos.MDUnit);
                acMethodBooking.MDUnit = deliveryNotePos.OutOrderPos.MDUnit;
            }
            else
            {
                acMethodBooking.OutwardQuantity = quantityUOM;
            }
            acMethodBooking.OutwardMaterial = deliveryNotePos.OutOrderPos.Material;
            acMethodBooking.OutOrderPos = deliveryNotePos.OutOrderPos;
            if (deliveryNotePos.OutOrderPos.OutOrder.CPartnerCompany != null)
                acMethodBooking.CPartnerCompany = deliveryNotePos.OutOrderPos.OutOrder.CPartnerCompany;
            // TODO: Restliche Parameter von acMethodBooking ausfüllen
            facilityPreBooking.ACMethodBooking = acMethodBooking;
            return facilityPreBooking;
        }

        public List<FacilityPreBooking> CancelFacilityPreBooking(ACComponent facilityManager, DatabaseApp dbApp, DeliveryNotePos deliveryNotePos)
        {
            List<FacilityPreBooking> bookings = new List<FacilityPreBooking>();
            ACMethodBooking acMethodClone = null;
            FacilityPreBooking facilityPreBooking = null;
            if (deliveryNotePos.OutOrderPos == null || deliveryNotePos.OutOrderPos.MDOutOrderPosState.OutOrderPosState == MDOutOrderPosState.OutOrderPosStates.Cancelled)
                return null;
            if (deliveryNotePos.OutOrderPos.EntityState != EntityState.Added)
            {
                deliveryNotePos.OutOrderPos.FacilityBooking_OutOrderPos.AutoLoad(deliveryNotePos.OutOrderPos.FacilityBooking_OutOrderPosReference, deliveryNotePos);
                deliveryNotePos.OutOrderPos.FacilityPreBooking_OutOrderPos.AutoLoad(deliveryNotePos.OutOrderPos.FacilityPreBooking_OutOrderPosReference, deliveryNotePos);
            }
            else
                return null;
            if (deliveryNotePos.OutOrderPos.FacilityPreBooking_OutOrderPos.Any())
                return null;
            foreach (FacilityBooking previousBooking in deliveryNotePos.OutOrderPos.FacilityBooking_OutOrderPos)
            {
                // Wenn einmal Storniert, dann kann nicht mehr storniert werden. Der Fall dürfte normalerweise nicht auftreten, 
                // da der Positionsstatus auch MDOutOrderPosState.OutOrderPosStates.Cancelled sein müsste
                if (previousBooking.FacilityBookingType == GlobalApp.FacilityBookingType.OutOrderPosCancel)
                    return null;
            }

            foreach (FacilityBooking previousBooking in deliveryNotePos.OutOrderPos.FacilityBooking_OutOrderPos)
            {
                if (previousBooking.FacilityBookingType != GlobalApp.FacilityBookingType.OutOrderPosOutwardMovement)
                    continue;
                acMethodClone = BookParamOutCancelClone(facilityManager, dbApp);
                string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(FacilityPreBooking), FacilityPreBooking.NoColumnName, FacilityPreBooking.FormatNewNo, this);
                facilityPreBooking = FacilityPreBooking.NewACObject(dbApp, deliveryNotePos.OutOrderPos, secondaryKey);
                ACMethodBooking acMethodBooking = acMethodClone.Clone() as ACMethodBooking;
                acMethodBooking.OutwardQuantity = previousBooking.OutwardQuantity * -1;
                if (previousBooking.MDUnit != null)
                    acMethodBooking.MDUnit = previousBooking.MDUnit;
                acMethodBooking.OutwardFacility = previousBooking.OutwardFacility;
                if (previousBooking.OutwardFacilityLot != null)
                    acMethodBooking.OutwardFacilityLot = previousBooking.OutwardFacilityLot;
                if (previousBooking.OutwardFacilityCharge != null)
                    acMethodBooking.OutwardFacilityCharge = previousBooking.OutwardFacilityCharge;
                if (previousBooking.OutwardMaterial != null)
                    acMethodBooking.OutwardMaterial = previousBooking.OutwardMaterial;
                else
                    acMethodBooking.OutwardMaterial = deliveryNotePos.OutOrderPos.Material;
                acMethodBooking.OutOrderPos = deliveryNotePos.OutOrderPos;
                if (previousBooking.CPartnerCompany != null)
                    acMethodBooking.CPartnerCompany = previousBooking.CPartnerCompany;
                facilityPreBooking.ACMethodBooking = acMethodBooking;
                bookings.Add(facilityPreBooking);
            }
            return bookings;
        }

        public List<FacilityPreBooking> CancelFacilityPreBooking(ACComponent facilityManager, DatabaseApp dbApp, DeliveryNote deliveryNote)
        {
            if (deliveryNote == null)
                return null;
            if (deliveryNote.EntityState != EntityState.Added)
                deliveryNote.DeliveryNotePos_DeliveryNote.AutoLoad(deliveryNote.DeliveryNotePos_DeliveryNoteReference, deliveryNote);
            List<FacilityPreBooking> result = null;
            foreach (DeliveryNotePos deliveryNotePos in deliveryNote.DeliveryNotePos_DeliveryNote)
            {
                var subResult = CancelFacilityPreBooking(facilityManager, dbApp, deliveryNotePos);
                if (subResult != null)
                {
                    if (result == null)
                        result = subResult;
                    else
                        result.AddRange(subResult);
                }
            }
            return result;
        }
        #endregion

        #endregion

        #region Invoice

        /*
         
        Info50062	en{'Invoice {0} created!'}de{'Rechnung {0} gemacht!'}
        Info50065	en{'Sales Order {0} created!'}de{'Kundenauftrag {0} gemacht!'}

        */

        #region Invoice -> OutOrder


        [ACMethodInfo("", "en{'Assign'}de{'Zuordnen'}", 9999, true, Global.ACKinds.MSMethodPrePost)]
        public Msg NewOutOrderFromOutOffer(DatabaseApp databaseApp, OutOffer outOffer)
        {
            Msg msg = null;
            try
            {
                string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(OutOrder), OutOrder.NoColumnName, OutOrder.FormatNewNo, this);
                OutOrder outOrder = OutOrder.NewACObject(databaseApp, null, secondaryKey);
                outOrder.OutOrderDate = DateTime.Now;
                outOrder.BasedOnOutOffer = outOffer;
                outOrder.MDOutOrderType = outOffer.MDOutOrderType;
                outOrder.MDTermOfPayment = outOffer.MDTermOfPayment;
                outOrder.CustomerCompany = outOffer.CustomerCompany;
                outOrder.IssuerCompanyAddress = outOffer.IssuerCompanyAddress;
                outOrder.IssuerCompanyPerson = outOffer.IssuerCompanyPerson;
                outOrder.DeliveryCompanyAddress = outOffer.DeliveryCompanyAddress;
                outOrder.BillingCompanyAddress = outOffer.BillingCompanyAddress;
                outOrder.MDCurrency = outOffer.MDCurrency;
                outOrder.TargetDeliveryDate = outOffer.TargetDeliveryDate;
                outOrder.TargetDeliveryMaxDate = outOffer.TargetDeliveryMaxDate;
                outOrder.MDTimeRange = outOffer.MDTimeRange;
                outOrder.MDDelivType = outOffer.MDDelivType;
                outOrder.PriceNet = outOffer.PriceNet;
                outOrder.PriceGross = outOffer.PriceGross;
                outOrder.SalesTax = outOffer.SalesTax;
                outOrder.Comment = outOffer.Comment;
                outOrder.XMLDesignStart = outOffer.XMLDesignStart;
                outOrder.XMLDesignEnd = outOffer.XMLDesignEnd;
                databaseApp.OutOrder.Add(outOrder);

                Dictionary<Guid, Guid> connection = new Dictionary<Guid, Guid>();

                foreach (OutOfferPos outOfferPos in outOffer.OutOfferPos_OutOffer)
                {
                    OutOrderPos outOrderPos = OutOrderPos.NewACObject(databaseApp, outOrder);

                    connection.Add(outOfferPos.OutOfferPosID, outOrderPos.OutOrderPosID);

                    outOrderPos.MDTimeRange = outOfferPos.MDTimeRange;

                    outOrderPos.MaterialPosTypeIndex = outOfferPos.MaterialPosTypeIndex;
                    outOrderPos.MDCountrySalesTax = outOfferPos.MDCountrySalesTax;
                    outOrderPos.MDCountrySalesTaxMDMaterialGroup = outOfferPos.MDCountrySalesTaxMDMaterialGroup;
                    outOrderPos.MDCountrySalesTaxMaterial = outOfferPos.MDCountrySalesTaxMaterial;
                    outOrderPos.Sequence = outOfferPos.Sequence;
                    outOrderPos.Material = outOfferPos.Material;
                    outOrderPos.MDUnit = outOfferPos.MDUnit;
                    outOrderPos.TargetQuantityUOM = outOfferPos.TargetQuantityUOM;
                    outOrderPos.TargetQuantity = outOfferPos.TargetQuantity;
                    outOrderPos.PriceNet = outOfferPos.PriceNet;
                    outOrderPos.PriceGross = outOfferPos.PriceGross;
                    outOrderPos.SalesTax = outOfferPos.SalesTax;
                    outOrderPos.Sequence = outOfferPos.Sequence;

                    outOrderPos.GroupSum = outOfferPos.GroupSum;
                    outOrderPos.TargetDeliveryDate = outOfferPos.TargetDeliveryDate;
                    outOrderPos.TargetDeliveryMaxDate = outOfferPos.TargetDeliveryMaxDate;
                    outOrderPos.TargetDeliveryPriority = outOfferPos.TargetDeliveryPriority;

                    outOrderPos.Comment = outOfferPos.Comment;
                    outOrderPos.Comment2 = outOfferPos.Comment2;
                    outOrderPos.XMLDesign = outOfferPos.XMLDesign;

                    outOrder.OutOrderPos_OutOrder.Add(outOrderPos);
                }

                // Update parents
                foreach (OutOfferPos outOfferPos in outOffer.OutOfferPos_OutOffer)
                {
                    if (outOfferPos.ParentOutOfferPosID != null)
                    {
                        Guid outOrderPosID = connection[outOfferPos.OutOfferPosID];
                        OutOrderPos relatedPos = outOrder.OutOrderPos_OutOrder.Where(c => c.OutOrderPosID == outOrderPosID).FirstOrDefault();
                        Guid parentOutOrderPosID = connection[outOfferPos.ParentOutOfferPosID ?? Guid.Empty];
                        OutOrderPos parentRelatedPos = outOrder.OutOrderPos_OutOrder.Where(c => c.OutOrderID == parentOutOrderPosID).FirstOrDefault();
                        relatedPos.OutOrderPos1_ParentOutOrderPos = parentRelatedPos;
                    }

                    if (outOfferPos.OutOfferPos1_GroupOutOfferPos != null)
                    {
                        Guid outOrderPosID = connection[outOfferPos.OutOfferPosID];
                        OutOrderPos relatedPos = outOrder.OutOrderPos_OutOrder.Where(c => c.OutOrderPosID == outOrderPosID).FirstOrDefault();
                        Guid groupOutOrderPosID = connection[outOfferPos.GroupOutOfferPosID ?? Guid.Empty];
                        relatedPos.GroupOutOrderPosID = groupOutOrderPosID;
                    }
                }

                databaseApp.OutOrder.Add(outOrder);
                databaseApp.ACSaveChanges();

                msg = new Msg() { MessageLevel = eMsgLevel.Info, Message = Root.Environment.TranslateMessage(this, "Info50065", outOrder.OutOrderNo) };
            }
            catch (Exception ec)
            {
                msg = new Msg() { MessageLevel = eMsgLevel.Exception, Message = ec.Message };
            }

            return msg;
        }

        #endregion

        #region Invoice -> Invoice

        [ACMethodInfo("", "en{'NewInvoiceFromOutDeliveryNote'}de{'NewInvoiceFromOutDeliveryNote'}", 9999, true, Global.ACKinds.MSMethodPrePost)]
        public Msg NewInvoiceFromOutDeliveryNote(DatabaseApp databaseApp, DeliveryNote deliveryNote, ref List<Invoice> invoices)
        {
            Msg msg = null;
            if (!PreExecute("NewInvoiceFromOutDeliveryNote"))
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "NewInvoiceFromOutDeliveryNote(0)",
                    Message = Root.Environment.TranslateMessage(this, "Info50002")
                };
            }
            try
            {
                var groupedByOrder = deliveryNote.DeliveryNotePos_DeliveryNote.Where(c => c.OutOrderPos != null).ToList().GroupBy(c => c.OutOrderPos.OutOrderID);

                foreach (var grp in groupedByOrder)
                {
                    OutOrder outOrder = null;
                    Invoice invoice = null;
                    foreach (var dnPos in grp)
                    {
                        int nr = 0;
                        if (outOrder == null || dnPos.OutOrderPos.OutOrder != outOrder)
                        {
                            nr = 0;
                            outOrder = dnPos.OutOrderPos.OutOrder;
                            string countryCode = outOrder.BillingCompanyAddress?.MDCountry?.MDKey;
                            if (!String.IsNullOrEmpty(countryCode))
                                countryCode = "-" + countryCode;
                            string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(Invoice), Invoice.NoColumnName, Invoice.FormatNewNo + countryCode, this);
                            invoice = Invoice.NewACObject(databaseApp, null, secondaryKey);
                            invoices.Add(invoice);
                            invoice.OutOrder = outOrder;
                            invoice.MDInvoiceState = MDInvoiceState.DefaultMDInvoiceState(databaseApp);
                            invoice.MDInvoiceType = MDInvoiceType.DefaultMDInvoiceType(databaseApp);
                            invoice.InvoiceDate = DateTime.Now;
                            invoice.CustomerCompany = outOrder.CustomerCompany;
                            invoice.BillingCompanyAddress = outOrder.BillingCompanyAddress;
                            invoice.DeliveryCompanyAddress = outOrder.DeliveryCompanyAddress;
                            invoice.IssuerCompanyAddress = outOrder.IssuerCompanyAddress;
                            invoice.Comment = outOrder.Comment;

                            invoice.MDCurrency = invoice.IssuerCompanyAddress?.MDCountry.MDCurrency;
                            invoice.UpdateExchangeRate();

                            invoice.IssuerCompanyPerson = outOrder.IssuerCompanyPerson;
                            invoice.MDTermOfPayment = outOrder.MDTermOfPayment;
                            invoice.XMLDesignStart = outOrder.XMLDesignStart;
                            invoice.XMLDesignEnd = outOrder.XMLDesignEnd;
                        }
                        nr++;
                        InvoicePos invoicePos = GetInvoicePos(databaseApp, invoice, nr, dnPos.OutOrderPos);
                        invoice.InvoicePos_Invoice.Add(invoicePos);
                    }
                }
                databaseApp.ACSaveChanges();
                msg = new Msg() { MessageLevel = eMsgLevel.Info, Message = Root.Environment.TranslateMessage(this, "Info50062", deliveryNote.DeliveryNoteNo) };
            }
            catch (Exception ec)
            {
                msg = new Msg() { MessageLevel = eMsgLevel.Exception, Message = ec.Message };
            }
            return msg;
        }

        [ACMethodInfo("", "en{'NewInvoiceFromOutOrder'}de{'NewInvoiceFromOutOrder'}", 9999, true, Global.ACKinds.MSMethodPrePost)]
        public Msg NewInvoiceFromOutOrder(DatabaseApp databaseApp, OutOrder outOrder, Invoice referenceInvoice, DateTime? invoiceDate = null)
        {
            Msg msg = null;
            if (!PreExecute("NewInvoiceFromOutOrder"))
            {
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Info,
                    ACIdentifier = "NewInvoiceFromOutOrder(0)",
                    Message = Root.Environment.TranslateMessage(this, "Info50002")
                };
            }
            try
            {
                if (!invoiceDate.HasValue)
                    invoiceDate = DateTime.Now;
                msg = ValidateCurrencyAndExchangeRate(outOrder, invoiceDate.Value);
                if (msg != null)
                    return msg;

                string countryCode = outOrder.BillingCompanyAddress?.MDCountry?.MDKey;
                if (!String.IsNullOrEmpty(countryCode))
                    countryCode = "-" + countryCode;

                string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(Invoice), Invoice.NoColumnName, Invoice.FormatNewNo + countryCode, this);
                Invoice invoice = Invoice.NewACObject(databaseApp, null, secondaryKey);
                invoice.OutOrder = outOrder;
                invoice.MDInvoiceState = MDInvoiceState.DefaultMDInvoiceState(databaseApp);
                invoice.MDInvoiceType = MDInvoiceType.DefaultMDInvoiceType(databaseApp);
                invoice.InvoiceDate = invoiceDate.Value;
                invoice.CustomerCompany = outOrder.CustomerCompany;
                invoice.BillingCompanyAddress = outOrder.BillingCompanyAddress;
                invoice.DeliveryCompanyAddress = outOrder.DeliveryCompanyAddress;
                invoice.IssuerCompanyAddress = outOrder.IssuerCompanyAddress;
                invoice.Comment = outOrder.Comment;

                invoice.Invoice1_ReferenceInvoice = referenceInvoice;

                invoice.MDCurrency = invoice.IssuerCompanyAddress.MDCountry.MDCurrency;
                invoice.UpdateExchangeRate();

                invoice.IssuerCompanyPerson = outOrder.IssuerCompanyPerson;
                invoice.MDTermOfPayment = outOrder.MDTermOfPayment;
                invoice.XMLDesignStart = outOrder.XMLDesignStart;
                invoice.XMLDesignEnd = outOrder.XMLDesignEnd;
                databaseApp.Invoice.Add(invoice);

                List<OutOrderPos> items =
                    outOrder
                    .OutOrderPos_OutOrder
                    .Where(c => c.ParentOutOrderPosID == null)
                    .OrderBy(c => c.Sequence)
                    .ToList();

                int nr = 0;
                foreach (OutOrderPos outOrderPos in items)
                {
                    nr++;
                    InvoicePos invoicePos = GetInvoicePos(databaseApp, invoice, nr, outOrderPos);
                    invoice.InvoicePos_Invoice.Add(invoicePos);
                }
                databaseApp.ACSaveChanges();
            }
            catch (Exception ec)
            {
                msg = new Msg() { MessageLevel = eMsgLevel.Exception, Message = ec.Message };
            }

            PostExecute("GenerateInvoice");
            return msg;
        }

        public Msg ValidateCurrencyAndExchangeRate(OutOrder outOrder, DateTime invoiceDate)
        {
            if (outOrder.IssuerCompanyAddress == null)
            {
                // Issuer address for invoice not set in order.
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Error,
                    ACIdentifier = "ValidateCurrencyAndExchangeRate(0)",
                    Message = Root.Environment.TranslateMessage(this, "Error50441")
                };
            }
            if (outOrder.IssuerCompanyAddress.MDCountry == null)
            {
                // Country was not assigned to the issuers address.
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Error,
                    ACIdentifier = "ValidateCurrencyAndExchangeRate(1)",
                    Message = Root.Environment.TranslateMessage(this, "Error50442")
                };
            }
            if (outOrder.IssuerCompanyAddress.MDCountry.MDCurrency == null)
            {
                // No currency was assigned to the issuers country.
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Error,
                    ACIdentifier = "ValidateCurrencyAndExchangeRate(2)",
                    Message = Root.Environment.TranslateMessage(this, "Error50443")
                };
            }
            if (!outOrder.MDCurrencyID.HasValue)
            {
                // The order has no currency.
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Error,
                    ACIdentifier = "ValidateCurrencyAndExchangeRate(3)",
                    Message = Root.Environment.TranslateMessage(this, "Error50444")
                };
            }
            if (outOrder.IssuerCompanyAddress.MDCountry.MDCurrencyID == outOrder.MDCurrencyID.Value)
                return null;
            var exchangeRate = outOrder.IssuerCompanyAddress.MDCountry.MDCurrency.GetExchangeRate(outOrder.MDCurrency, invoiceDate);
            if (exchangeRate == null)
            {
                // There is no valid exchange rate for today. Please open the businesss object for exchange rates and add a exchange rate for this invoice date.
                return new Msg
                {
                    Source = GetACUrl(),
                    MessageLevel = eMsgLevel.Error,
                    ACIdentifier = "ValidateCurrencyAndExchangeRate(4)",
                    Message = Root.Environment.TranslateMessage(this, "Error50445")
                };
            }
            return null;
        }

        /// <summary>
        /// Copies an existing invoice and creates a new invoice as a storno (credit note) or corrected reissue.
        /// The new invoice references the original incorrect invoice via Invoice1_ReferenceInvoice.
        /// </summary>
        /// <param name="databaseApp">The database context</param>
        /// <param name="sourceInvoice">The original incorrect invoice to copy</param>
        /// <param name="eInvoiceType">The e-invoice type to set (e.g. credit note for storno, corrected invoice for a corrected reissue)</param>
        /// <param name="referenceInvoice">The original incorrect invoice to reference (usually the same as sourceInvoice)</param>
        /// <param name="negateAmounts">
        /// If true the copied invoice is created as a negative document: the quantities
        /// (TargetQuantityUOM, TargetQuantity) and the invoice totals (PriceNet, PriceGross) are negated.
        /// The unit prices on the positions (PriceNet, PriceGross) stay positive, so the negative quantity
        /// reverses the line (TotalPrice = TargetQuantity * PriceNet becomes negative).
        /// </param>
        /// <param name="eInvoiceBusinessProcessType">
        /// Optional e-invoice business process type to set on the new invoice.
        /// When null or empty the field is left unchanged.
        /// </param>
        /// <returns>The newly created invoice</returns>
        [ACMethodInfo("", "en{'CopyInvoiceForStorno'}de{'Rechnung für Storno kopieren'}", 9999, true, Global.ACKinds.MSMethodPrePost)]
        public Invoice CopyInvoiceForStorno(DatabaseApp databaseApp, Invoice sourceInvoice, int? eInvoiceType, Invoice referenceInvoice, bool negateAmounts = false, string eInvoiceBusinessProcessType = null)
        {
            Invoice newInvoice = null;
            try
            {
                if (sourceInvoice == null)
                    return null;

                string countryCode = sourceInvoice.BillingCompanyAddress?.MDCountry?.MDKey;
                if (!String.IsNullOrEmpty(countryCode))
                    countryCode = "-" + countryCode;
                string secondaryKey = Root.NoManager.GetNewNo(Database, typeof(Invoice), Invoice.NoColumnName, Invoice.FormatNewNo + countryCode, this);
                newInvoice = Invoice.NewACObject(databaseApp, null, secondaryKey);

                // Copy header fields from the source invoice
                newInvoice.OutOrder = sourceInvoice.OutOrder;
                newInvoice.MDInvoiceState = sourceInvoice.MDInvoiceState;
                newInvoice.MDInvoiceType = sourceInvoice.MDInvoiceType;
                newInvoice.InvoiceDate = DateTime.Now;
                newInvoice.CustomerCompany = sourceInvoice.CustomerCompany;
                newInvoice.BillingCompanyAddress = sourceInvoice.BillingCompanyAddress;
                newInvoice.DeliveryCompanyAddress = sourceInvoice.DeliveryCompanyAddress;
                newInvoice.IssuerCompanyAddress = sourceInvoice.IssuerCompanyAddress;
                newInvoice.Comment = sourceInvoice.Comment;
                newInvoice.MDCurrency = sourceInvoice.MDCurrency;
                newInvoice.UpdateExchangeRate();
                newInvoice.IssuerCompanyPerson = sourceInvoice.IssuerCompanyPerson;
                newInvoice.MDTermOfPayment = sourceInvoice.MDTermOfPayment;
                newInvoice.XMLDesignStart = sourceInvoice.XMLDesignStart;
                newInvoice.XMLDesignEnd = sourceInvoice.XMLDesignEnd;
                // Negative document: the invoice totals are negated (the positions are negated as well)
                newInvoice.PriceNet = negateAmounts ? -sourceInvoice.PriceNet : sourceInvoice.PriceNet;
                newInvoice.PriceGross = negateAmounts ? -sourceInvoice.PriceGross : sourceInvoice.PriceGross;

                // Set the e-invoice type (e.g. credit note for storno, corrected invoice for a corrected reissue)
                newInvoice.EInvoiceType = eInvoiceType;

                // Optional e-invoice business process type
                if (!string.IsNullOrEmpty(eInvoiceBusinessProcessType))
                    newInvoice.EInvoiceBusinessProcessType = eInvoiceBusinessProcessType;

                // Reference the original incorrect invoice for the audit trail
                newInvoice.Invoice1_ReferenceInvoice = referenceInvoice;

                databaseApp.Invoice.Add(newInvoice);

                // Copy all invoice positions
                int nr = 0;
                foreach (InvoicePos sourcePos in sourceInvoice.InvoicePos_Invoice.OrderBy(c => c.Sequence))
                {
                    nr++;
                    InvoicePos newPos = InvoicePos.NewACObject(databaseApp, newInvoice);
                    newPos.Sequence = nr;
                    newPos.Material = sourcePos.Material;
                    newPos.MDUnit = sourcePos.MDUnit;
                    // Negative document: negate the quantity, the unit prices stay positive
                    // (TotalPrice = TargetQuantity * PriceNet becomes negative)
                    newPos.TargetQuantityUOM = negateAmounts ? -sourcePos.TargetQuantityUOM : sourcePos.TargetQuantityUOM;
                    newPos.TargetQuantity = negateAmounts ? -sourcePos.TargetQuantity : sourcePos.TargetQuantity;
                    newPos.PriceNet = sourcePos.PriceNet;
                    newPos.PriceGross = sourcePos.PriceGross;
                    newPos.SalesTax = sourcePos.SalesTax;
                    newPos.MDCountrySalesTax = sourcePos.MDCountrySalesTax;
                    newPos.MDCountrySalesTaxMDMaterialGroup = sourcePos.MDCountrySalesTaxMDMaterialGroup;
                    newPos.MDCountrySalesTaxMaterial = sourcePos.MDCountrySalesTaxMaterial;
                    newPos.Comment = sourcePos.Comment;
                    newPos.XMLDesign = sourcePos.XMLDesign;
                    newInvoice.InvoicePos_Invoice.Add(newPos);
                }

                Msg msg = databaseApp.ACSaveChanges();
                if (msg != null)
                {
                    this.Messages.LogMessageMsg(msg);
                    throw new Exception("Error saving new invoice for storno: " + msg.Message);
                }
            }
            catch (Exception ec)
            {
                if (newInvoice != null && newInvoice.EntityState == EntityState.Added)
                {
                    databaseApp.Invoice.Remove(newInvoice);
                }
                throw new Exception("Error copying invoice for storno: " + ec.Message, ec);
            }
            return newInvoice;
        }

        #endregion

        #region Complete Delivery Note

        public MsgWithDetails CompleteOutDeliveryNote(DatabaseApp dbApp, DeliveryNote deliveryNote)
        {
            OutOrder outOrder = deliveryNote.DeliveryNotePos_DeliveryNote.Select(c => c.OutOrderPos.OutOrder).FirstOrDefault();
            CompleteOutDeliveryNote(dbApp, deliveryNote, outOrder);
            return dbApp.ACSaveChanges();
        }

        public void CompleteOutDeliveryNote(DatabaseApp dbApp, DeliveryNote deliveryNote, OutOrder outOrder)
        {
            deliveryNote.MDDelivNoteState = dbApp.MDDelivNoteState.FirstOrDefault(c => c.MDDelivNoteStateIndex == (short)MDDelivNoteState.DelivNoteStates.Completed);
            OutOrderPos[] lines = outOrder.OutOrderPos_OutOrder.ToArray();
            FacilityPreBooking[] preBookings = lines.SelectMany(c => c.FacilityPreBooking_OutOrderPos).ToArray();
            foreach (FacilityPreBooking preBooking in preBookings)
                preBooking.DeleteACObject(dbApp, false);
            MDOutOrderPosState completedState = s_cQry_OutOrderCompleted(dbApp).FirstOrDefault();
            foreach (OutOrderPos line in lines)
                line.MDOutOrderPosState = completedState;
            outOrder.MDOutOrderState = dbApp.MDOutOrderState.FirstOrDefault(c => c.MDOutOrderStateIndex == (short)MDOutOrderState.OutOrderStates.Completed);
        }

        #endregion

        #region Invoice -> IOutOrder & IOutOrderPosBSO

        [ACMethodInfo("", "en{'HanldeIOrderPosPropertyChange'}de{'HanldeIOrderPosPropertyChange'}", 9999, true, Global.ACKinds.MSMethodPrePost)]
        public void HandleIOrderPropertyChange(string propertyName, IOutOrder item)
        {
            if (item != null)
            {
                switch (propertyName)
                {
                    case "CustomerCompanyID":
                        if (item.CustomerCompany != null)
                        {
                            item.BillingCompanyAddress = item.CustomerCompany.BillingCompanyAddress;
                            item.DeliveryCompanyAddress = item.CustomerCompany.DeliveryCompanyAddress;
                        }
                        else
                        {
                            item.BillingCompanyAddress = null;
                            item.DeliveryCompanyAddress = null;
                        }
                        break;
                    case "BillingCompanyAddressID":
                        if (item.BillingCompanyAddress != null && item.BillingCompanyAddress.MDCountry != null && item.MDCurrency == null)
                        {
                            item.MDCurrency = item.BillingCompanyAddress.MDCountry.MDCurrency;
                        }
                        break;
                }
            }

        }

        [ACMethodInfo("", "en{'HanldeIOrderPosPropertyChange'}de{'HanldeIOrderPosPropertyChange'}", 9999, true, Global.ACKinds.MSMethodPrePost)]
        public void HandleIOrderPosPropertyChange(DatabaseApp databaseApp, IOutOrderPosBSO callerObject, string propertyName,
            IOutOrder outOrder, IOutOrderPos posItem, List<IOutOrderPos> posItems, CompanyAddress billingCompanyAddress)
        {
            if (posItem != null && !posItem.InRecalculation)
            {
                try
                {
                    posItem.InRecalculation = true;
                    switch (propertyName)
                    {
                        case "MaterialID":
                            {
                                callerObject.OnPropertyChanged("MDUnitList");
                                //if (posItem.Material != null && posItem.Material.BaseMDUnit != null)
                                //    callerObject.CurrentMDUnit = posItem.Material.BaseMDUnit;
                                //else
                                //    callerObject.CurrentMDUnit = null;

                                posItem.MDUnit = posItem.Material?.BaseMDUnit;
                                posItem.OnEntityPropertyChanged("MDUnit");

                                callerObject.OnPropertyChanged("CurrentOutOfferPos");

                                if (posItem.Material != null)
                                {

                                    // TODO: scenario if past document is updated: Valid time is document time
                                    DateTime now = DateTime.Now;

                                    callerObject.SelectedPriceListMaterial = null;


                                    if (billingCompanyAddress != null)
                                    {
                                        callerObject.PriceListMaterialItems =
                                        databaseApp
                                        .PriceListMaterial
                                        .Where(c =>
                                                    c.PriceList.MDCurrencyID == billingCompanyAddress.Company.MDCurrencyID
                                                    && c.MaterialID == posItem.Material.MaterialID
                                                    && c.PriceList.DateFrom < now
                                                    && (!c.PriceList.DateTo.HasValue || c.PriceList.DateTo > now)
                                                )
                                        .ToList();
                                        if (callerObject.PriceListMaterialItems.Any())
                                            callerObject.SelectedPriceListMaterial = callerObject.PriceListMaterialItems.FirstOrDefault();

                                        ActualSalesTax countrySalesTaxModel = null;
                                        // Fetch sales tax for same country if Tendant 
                                        UserSettings userSettings = databaseApp.UserSettings.FirstOrDefault(c => c.VBUserID == Root.Environment.User.VBUserID);
                                        if (userSettings != null && userSettings.InvoiceCompanyAddress != null)
                                        {
                                            if (userSettings.InvoiceCompanyAddress.MDCountryID == billingCompanyAddress.MDCountryID)
                                                countrySalesTaxModel = GetActualSalesTax(userSettings.InvoiceCompanyAddress.MDCountry, posItem.Material, now);
                                        }

                                        if (countrySalesTaxModel != null)
                                        {
                                            if (countrySalesTaxModel.MDCountrySalesTaxMaterial != null)
                                            {
                                                posItem.SalesTax = countrySalesTaxModel.MDCountrySalesTaxMaterial.SalesTax;
                                                posItem.MDCountrySalesTaxMaterial = countrySalesTaxModel.MDCountrySalesTaxMaterial;
                                            }
                                            else if (countrySalesTaxModel.MDCountrySalesTaxMDMaterialGroup != null)
                                            {
                                                posItem.SalesTax = countrySalesTaxModel.MDCountrySalesTaxMDMaterialGroup.SalesTax;
                                                posItem.MDCountrySalesTaxMDMaterialGroup = countrySalesTaxModel.MDCountrySalesTaxMDMaterialGroup;
                                            }
                                            else if (countrySalesTaxModel.MDCountrySalesTax != null)
                                            {
                                                posItem.SalesTax = countrySalesTaxModel.MDCountrySalesTax.SalesTax;
                                                posItem.MDCountrySalesTax = countrySalesTaxModel.MDCountrySalesTax;
                                            }
                                        }

                                        if (posItem.SalesTax > 0)
                                            posItem.PriceGross = posItem.PriceNet + (decimal)posItem.SalesTaxAmount;
                                    }
                                }
                            }
                            break;
                        case "TargetQuantityUOM":
                        case "MDUnitID":
                            {
                                if (posItem.Material != null && posItem.MDUnit != null)
                                {
                                    posItem.TargetQuantity = posItem.Material.ConvertToBaseQuantity(posItem.TargetQuantityUOM, posItem.MDUnit);
                                    //CurrentOutOfferPos.TargetWeight = CurrentOutOfferPos.Material.ConvertToBaseWeight(CurrentOutOfferPos.TargetQuantityUOM, CurrentOutOfferPos.MDUnit);
                                }

                                posItem.OnEntityPropertyChanged("TotalPrice");
                                posItem.OnEntityPropertyChanged("TotalSalesTax");
                                posItem.OnEntityPropertyChanged("TotalPriceWithTax");
                                posItem.OnEntityPropertyChanged("ForeignTotalPrice");
                                posItem.OnEntityPropertyChanged("ForeignTotalPriceWithTax");
                                callerObject.OnPricePropertyChanged();
                                CalculateTaxOverview(callerObject, outOrder, posItems);
                            }
                            break;
                        case "PriceNet":
                            posItem.OnEntityPropertyChanged("SalesTaxAmount");
                            posItem.PriceGross = posItem.PriceNet + (decimal)posItem.SalesTaxAmount;
                            callerObject.OnPricePropertyChanged();
                            CalculateTaxOverview(callerObject, outOrder, posItems);
                            posItem.OnEntityPropertyChanged("TotalPrice");
                            posItem.OnEntityPropertyChanged("TotalSalesTax");
                            posItem.OnEntityPropertyChanged("TotalPriceWithTax");
                            posItem.OnEntityPropertyChanged("ForeignTotalPrice");
                            posItem.OnEntityPropertyChanged("ForeignTotalPriceWithTax");
                            break;
                        case "PriceGross":
                            if (posItem.PriceGross < 0)
                                posItem.SalesTax = 0;

                            posItem.PriceNet = posItem.PriceGross - (decimal)posItem.SalesTaxAmount;
                            posItem.OnEntityPropertyChanged("SalesTaxAmount");
                            callerObject.OnPricePropertyChanged();

                            CalculateTaxOverview(callerObject, outOrder, posItems);

                            posItem.OnEntityPropertyChanged("TotalPrice");
                            posItem.OnEntityPropertyChanged("TotalSalesTax");
                            posItem.OnEntityPropertyChanged("TotalPriceWithTax");
                            posItem.OnEntityPropertyChanged("ForeignTotalPrice");
                            posItem.OnEntityPropertyChanged("ForeignTotalPriceWithTax");
                            break;
                        case "SalesTax":
                            posItem.OnEntityPropertyChanged("SalesTaxAmount");
                            posItem.PriceGross = posItem.PriceNet + (decimal)posItem.SalesTaxAmount;
                            // clean up tax connections
                            posItem.MDCountrySalesTaxMaterial = null;
                            posItem.MDCountrySalesTaxMDMaterialGroup = null;
                            posItem.MDCountrySalesTax = null;
                            if (billingCompanyAddress != null)
                            {
                                DateTime now = DateTime.Now;
                                ActualSalesTax countrySalesTaxModel = GetActualSalesTax(billingCompanyAddress.MDCountry, posItem.Material, now);
                                if (countrySalesTaxModel.MDCountrySalesTaxMaterial != null && countrySalesTaxModel.MDCountrySalesTaxMaterial.SalesTax == posItem.SalesTax)
                                    posItem.MDCountrySalesTaxMaterial = countrySalesTaxModel.MDCountrySalesTaxMaterial;
                                else if (countrySalesTaxModel.MDCountrySalesTaxMDMaterialGroup != null && countrySalesTaxModel.MDCountrySalesTaxMDMaterialGroup.SalesTax == posItem.SalesTax)
                                    posItem.MDCountrySalesTaxMDMaterialGroup = countrySalesTaxModel.MDCountrySalesTaxMDMaterialGroup;
                                else if (countrySalesTaxModel.MDCountrySalesTax != null && countrySalesTaxModel.MDCountrySalesTax.SalesTax == posItem.SalesTax)
                                    posItem.MDCountrySalesTax = countrySalesTaxModel.MDCountrySalesTax;
                            }
                            callerObject.OnPricePropertyChanged();
                            CalculateTaxOverview(callerObject, outOrder, posItems);
                            posItem.OnEntityPropertyChanged("TotalPrice");
                            posItem.OnEntityPropertyChanged("TotalSalesTax");
                            posItem.OnEntityPropertyChanged("TotalPriceWithTax");
                            posItem.OnEntityPropertyChanged("ForeignTotalPrice");
                            posItem.OnEntityPropertyChanged("ForeignTotalPriceWithTax");
                            break;
                    }
                }
                finally
                {
                    posItem.InRecalculation = false;
                }
            }

        }

        public void CalculateTaxOverview(IOutOrderPosBSO callerObject, IOutOrder outOrder, List<IOutOrderPos> posItems)
        {
            string documentLangCode = GetDocumentLangCode(outOrder);
            string langCode = !string.IsNullOrEmpty(documentLangCode) ? documentLangCode : Root.CurrentInvokingUser.VBLanguage.VBLanguageCode;
            List<MDCountrySalesTax> mdCountrySalesTax = GetTaxOverviewList(langCode, outOrder, posItems);
            callerObject.TaxOverviewList = mdCountrySalesTax;
            decimal totalTax = mdCountrySalesTax.Sum(c => c.SalesTax);
            outOrder.PriceNet = (decimal)outOrder.PosPriceNetTotal;
            outOrder.PriceGross = ((decimal)outOrder.PosPriceNetTotal + totalTax);
        }

        #endregion

        #region Invoice -> Private

        private ActualSalesTax GetActualSalesTax(MDCountry country, Material material, DateTime dateTime)
        {
            ActualSalesTax model = new ActualSalesTax();
            model.MDCountrySalesTax =
                   country
                   .MDCountrySalesTax_MDCountry
                   .FirstOrDefault(c =>
                           c.MDCountryID == country.MDCountryID
                           && c.DateFrom < dateTime
                           && (!c.DateTo.HasValue || c.DateTo > dateTime)
                   );

            model.MDCountrySalesTaxMDMaterialGroup =
                material
                .MDMaterialGroup
                .MDCountrySalesTaxMDMaterialGroup_MDMaterialGroup
                .FirstOrDefault(c =>
                        c.MDCountrySalesTax.MDCountryID == country.MDCountryID
                        && c.MDCountrySalesTax.DateFrom < dateTime
                        && (!c.MDCountrySalesTax.DateTo.HasValue || c.MDCountrySalesTax.DateTo > dateTime)
                );

            model.MDCountrySalesTaxMaterial =
                material
                .MDCountrySalesTaxMaterial_Material
                .FirstOrDefault(c =>
                        c.MDCountrySalesTax.MDCountryID == country.MDCountryID
                        && c.MDCountrySalesTax.DateFrom < dateTime
                        && (!c.MDCountrySalesTax.DateTo.HasValue || c.MDCountrySalesTax.DateTo > dateTime)
                );
            return model;
        }

        private InvoicePos GetInvoicePos(DatabaseApp databaseApp, Invoice invoice, int nr, OutOrderPos outOrderPos)
        {
            InvoicePos invoicePos = InvoicePos.NewACObject(databaseApp, invoice);
            invoicePos.XMLDesign = GetDefaultTemplate();
            invoicePos.Sequence = nr;

            invoicePos.Material = outOrderPos.Material;
            invoicePos.MDUnit = outOrderPos.MDUnit;
            invoicePos.TargetQuantityUOM = outOrderPos.TargetQuantityUOM;
            invoicePos.TargetQuantity = invoicePos.MDUnit != null ?
                invoicePos.MDUnit.ConvertToUnit(invoicePos.TargetQuantityUOM, invoicePos.Material.BaseMDUnit)
                : invoicePos.TargetQuantityUOM;

            if (invoice.MDCurrencyExchange != null)
            {
                invoicePos.ForeignPriceNet = outOrderPos.PriceNet;
                invoicePos.ForeignPriceGross = outOrderPos.PriceGross;
            }
            else
            {
                invoicePos.PriceNet = outOrderPos.PriceNet;
                invoicePos.PriceGross = outOrderPos.PriceGross;
            }
            invoicePos.SalesTax = outOrderPos.SalesTax;

            invoicePos.MDCountrySalesTax = outOrderPos.MDCountrySalesTax;
            invoicePos.MDCountrySalesTaxMDMaterialGroup = outOrderPos.MDCountrySalesTaxMDMaterialGroup;
            invoicePos.MDCountrySalesTaxMaterial = outOrderPos.MDCountrySalesTaxMaterial;

            OutOrderPos topPos = outOrderPos.TopParentOutOrderPos;
            OutOrderPos invoicePosRelation = OutOrderPos.NewACObject(databaseApp, topPos);

            invoicePosRelation.TargetQuantityUOM = outOrderPos.TargetQuantityUOM;
            invoicePosRelation.TargetQuantity = outOrderPos.TargetQuantity;
            invoicePosRelation.ActualQuantityUOM = outOrderPos.ActualQuantityUOM;
            invoicePosRelation.ActualQuantity = outOrderPos.ActualQuantity;
            invoicePosRelation.CalledUpQuantityUOM = outOrderPos.CalledUpQuantityUOM;
            invoicePosRelation.CalledUpQuantity = outOrderPos.CalledUpQuantity;
            invoicePosRelation.ExternQuantityUOM = outOrderPos.ExternQuantityUOM;
            invoicePosRelation.ExternQuantity = outOrderPos.ExternQuantity;

            invoicePos.OutOrderPos = invoicePosRelation;
            invoicePos.XMLDesign = outOrderPos.XMLDesign;
            return invoicePos;
        }

        private List<MDCountrySalesTax> GetTaxOverviewList(string langCode, IOutOrder outOrder, List<IOutOrderPos> positions)
        {
            List<MDCountrySalesTax> mDCountrySalesTaxes = new List<MDCountrySalesTax>();
            string vatFormat = "{0} %";
            //string vatFormat = Root.Environment.TranslateMessageLC(this, "Info50066", langCode);
            //string vatFormat = "VAT with {0} %";
            //if (billingcompanyAddress?.MDCountry?.MDCountryName == "DE")
            //    vatFormat = "MwSt. mit {0} %";

            if (outOrder.PosPriceNetDiscount < 0)
            {
                var percent = (decimal)((Math.Abs(outOrder.PosPriceNetDiscount) / outOrder.PosPriceNetSum) * 100);

                mDCountrySalesTaxes = positions
                                        .Where(c => c.Sequence < 1000)
                                        .Select(x => new Tuple<decimal, decimal>(x.SalesTax, (x.PriceNet - (x.PriceNet * (percent / 100))) * (decimal)x.TargetQuantity * (x.SalesTax / 100)))
                                        .GroupBy(t => t.Item1)
                                        .Select(o => new MDCountrySalesTax()
                                        {
                                            MDKey = string.Format(vatFormat, o.Key.ToString("N2")),
                                            SalesTax = o.Sum(s => s.Item2)
                                        })
                                        .ToList();
            }
            else
            {
                mDCountrySalesTaxes = positions
                                        .Where(c => c.SalesTax > 0)
                                        .GroupBy(g => g.SalesTax)
                                        .Select(o => new MDCountrySalesTax()
                                        {
                                            MDKey = string.Format(vatFormat, o.Key.ToString("N2")),
                                            SalesTax = (decimal)o.Sum(s => s.TotalSalesTax)
                                        })
                                        .ToList();
            }
            return mDCountrySalesTaxes;
        }

        private string GetDocumentLangCode(IOutOrder outOrder)
        {
            if (outOrder.BillingCompanyAddress == null)
                return null;
            string langCode = "en";
            string countryMDKey = outOrder.BillingCompanyAddress?.MDCountry?.MDKey;
            if (string.IsNullOrEmpty(countryMDKey))
                return langCode;
            switch (countryMDKey)
            {
                case "HR":
                    langCode = "hr";
                    break;
                case "D":
                    langCode = "de";
                    break;
            }
            return langCode;
        }

        #endregion

        #endregion

        #endregion

    }
}


