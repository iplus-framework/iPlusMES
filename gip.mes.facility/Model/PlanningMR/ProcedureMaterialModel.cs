using gip.core.datamodel;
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
        public string MaterialNo { get; set; } = "";
        public string MaterialName1 { get; set; } = "";
        public short ProcedureIndex { get; set; }
        /// <summary>Material.IsIntermediate (semi-finished product produced by another partslist).</summary>
        public bool IsIntermediate { get; set; }
        public string Unit { get; set; } = "";
        /// <summary>OutOrder positions in the last 365 days.</summary>
        public int RecentOrderCount { get; set; }
        /// <summary>FacilityBookings with this material outward in the last 365 days.</summary>
        public int RecentBookingCount { get; set; }
        /// <summary>Sum of MaterialStock.StockQuantity.</summary>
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
