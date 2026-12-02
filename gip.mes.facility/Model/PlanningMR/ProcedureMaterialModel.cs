using gip.core.datamodel;
using gip.mes.datamodel;
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace gip.mes.facility
{
    /// <summary>
    /// Test-data read model: material with its current MRP procedure and usage evidence counts
    /// (mrp-playground P1, MaterialsTest tab). INotifyPropertyChanged because the grid binds
    /// the IsSelected checkbox (iPlus row-selection pattern — editing happens through bulk
    /// commands on selected rows, never directly in the grid).
    /// </summary>
    [ACClassInfo(Const.PackName_VarioFacility, "en{'ProcedureMaterialModel'}de{'ProcedureMaterialModel'}", Global.ACKinds.TACSimpleClass, Global.ACStorableTypes.NotStorable, true, false)]
    public class ProcedureMaterialModel : INotifyPropertyChanged
    {
        public Guid MaterialID { get; set; }

        [ACPropertyInfo(999, nameof(MaterialNo), ConstApp.MaterialNo)]
        public string MaterialNo { get; set; } = "";


        [ACPropertyInfo(999, nameof(MaterialName1), ConstApp.Name)]
        public string MaterialName1 { get; set; } = "";


        [ACPropertyInfo(999, nameof(ProcedureIndex), ConstApp.MRPProcedure)]
        public short ProcedureIndex { get; set; }

        /// <summary>Material.IsIntermediate (semi-finished product produced by another partslist).</summary>
        [ACPropertyInfo(999, nameof(IsIntermediate), ConstApp.FinalIntermediate)]
        public bool IsIntermediate { get; set; }


        [ACPropertyInfo(999, nameof(ProcedureIndex), ConstApp.MDUnit)]
        public string Unit { get; set; } = "";

        /// <summary>OutOrder positions in the last 365 days.</summary>
        [ACPropertyInfo(999, nameof(RecentOrderCount), "en{'Order count'}de{'Order count'}")]
        public int RecentOrderCount { get; set; }

        /// <summary>FacilityBookings with this material outward in the last 365 days.</summary>
        [ACPropertyInfo(999, nameof(RecentBookingCount), "en{'Booking count'}de{'Booking count'}")]
        public int RecentBookingCount { get; set; }


        /// <summary>Sum of MaterialStock.StockQuantity.</summary>
        [ACPropertyInfo(999, nameof(StockQuantity), ConstApp.StockQuantity)]
        public double StockQuantity { get; set; }

        private bool _IsSelected;
        /// <summary>Row selection checkbox for the bulk procedure command (not a database field).</summary>
        [ACPropertyInfo(999, "IsSelected", Const.Select)]
        public bool IsSelected
        {
            get { return _IsSelected; }
            set
            {
                if (_IsSelected != value)
                {
                    _IsSelected = value;
                    OnPropertyChanged(nameof(IsSelected));
                }
            }
        }

        #region INotifyPropertyChanged
        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        #endregion
    }
}
