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
    [ACClassInfo(Const.PackName_VarioPurchase, "en{'Number provider for Invoice numbers'}de{'Nummern generator für Rechnungen'}", Global.ACKinds.TPARole, Global.ACStorableTypes.NotStorable, false, false)]
    public partial class ACNoProviderInvoice : PARole, IACVBNoProvider
    {
        #region c´tors
        public ACNoProviderInvoice(gip.core.datamodel.ACClass acType, IACObject content, IACObject parentACObject, ACValueList parameter, string acIdentifier = "")
            : base(acType, content, parentACObject, parameter, acIdentifier)
        {
        }
        #endregion

        #region Public Methods
        public string GetNewNo(IACVBNoManager parentManager, Database iplusContext, IACEntityObjectContext appContext,
                                Type type, string entityNoFieldName, string formatNewNo, core.datamodel.VBNoConfiguration vbNoConfiguration, IACComponent invoker = null)
        {
            DatabaseApp dbApp = appContext as DatabaseApp;
            if (dbApp == null)
                return (parentManager as ACVBNoManager).GetNextNo(vbNoConfiguration, formatNewNo);

            //UserSettings userSettings = dbApp.UserSettings
            //                            .Include(c => c.InvoiceCompanyAddress)
            //                            .Include(c => c.InvoiceCompanyAddress.MDCountry)
            //                            .FirstOrDefault(c => c.VBUserID == Root.Environment.User.VBUserID);

            //bool userSettingsIsHR = userSettings != null
            //    && userSettings.InvoiceCompanyAddress != null
            //    && userSettings.InvoiceCompanyAddress.MDCountry != null
            //    && userSettings.InvoiceCompanyAddress.MDCountry.MDKey.StartsWith("HR");


            bool isHRInvoice = formatNewNo.Contains("-HR");

            DateTime now = DateTime.Now;
            DateTime from = new DateTime(now.Year, 1, 1);
            DateTime to = new DateTime(now.Year + 1, 1, 1);
            string invoiceNoPrefix = String.Format("{0}/", now.Year);
            string invoiceNoSuffix = isHRInvoice ? "/1" : "/2";

            List<string> invoiceNos = dbApp.Invoice
                .Where(c =>
                    c.InvoiceDate >= from
                    && c.InvoiceDate < to
                    && c.InvoiceNo.StartsWith(invoiceNoPrefix)
                    && c.InvoiceNo.EndsWith(invoiceNoSuffix)
                )
                .Select(c => c.InvoiceNo)
                .ToList();
            int lastInvoiceNoThisYear = 0;
            foreach (string invoiceNo in invoiceNos)
            {
                if (String.IsNullOrEmpty(invoiceNo))
                    continue;
                string[] parts = invoiceNo.Split('/');
                if (parts != null && parts.Length == 4)
                {
                    int invoiceNoThisYear = 0;
                    if (Int32.TryParse(parts[1], out invoiceNoThisYear) && invoiceNoThisYear > lastInvoiceNoThisYear)
                        lastInvoiceNoThisYear = invoiceNoThisYear;
                }
            }
            lastInvoiceNoThisYear++;
            return String.Format("{0}/{1}/{2}/{3}", now.Year, lastInvoiceNoThisYear, "1", isHRInvoice ? "1" : "2");
        }

        private readonly Type _InvoiceType = typeof(Invoice);
        public bool IsHandlerForType(Type type, string entityNoFieldName)
        {
            return type == _InvoiceType;
        }

        #endregion

    }
}


