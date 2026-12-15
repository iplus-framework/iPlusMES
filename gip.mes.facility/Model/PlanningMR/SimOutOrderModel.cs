using gip.core.datamodel;
using gip.mes.datamodel;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace gip.mes.facility
{
    /// <summary>
    /// Test-data read model: generated [MRP-SIM] OutOrder for the OutOrders tab
    /// (mrp-playground P1). Every grid-bound property carries [ACPropertyInfo] —
    /// the VB framework only shows properties decorated with it.
    /// INotifyPropertyChanged so the master/detail binding (SelectedSimOutOrder)
    /// refreshes SelectedSimOutOrderPositions when the selected row changes.
    /// </summary>
    [ACClassInfo(Const.PackName_VarioFacility, "en{'SimOutOrderModel'}de{'SimOutOrderModel'}", Global.ACKinds.TACSimpleClass, Global.ACStorableTypes.NotStorable, true, false)]
    public class SimOutOrderModel : INotifyPropertyChanged
    {
        public Guid OutOrderID { get; set; }

        [ACPropertyInfo(999, nameof(OutOrderNo), ConstApp.OrderNo)]
        public string OutOrderNo { get; set; } = "";

        [ACPropertyInfo(999, nameof(CustomerName), "en{'Customer'}de{'Kunde'}")]
        public string CustomerName { get; set; } = "";

        [ACPropertyInfo(999, nameof(TargetDeliveryDate), ConstApp.TargetDeliveryDate)]
        public DateTime TargetDeliveryDate { get; set; }

        [ACPropertyInfo(999, nameof(PosCount), "en{'Position count'}de{'Positionsanzahl'}")]
        public int PosCount { get; set; }

        [ACPropertyInfo(999, nameof(Positions), "en{'Positions'}de{'Positionen'}")]
        public List<SimOutOrderPosModel> Positions { get; set; } = new List<SimOutOrderPosModel>();

        #region INotifyPropertyChanged
        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        #endregion
    }

    /// <summary>
    /// One position line of a [MRP-SIM] OutOrder (detail grid row).
    /// </summary>
    [ACClassInfo(Const.PackName_VarioFacility, "en{'SimOutOrderPosModel'}de{'SimOutOrderPosModel'}", Global.ACKinds.TACSimpleClass, Global.ACStorableTypes.NotStorable, true, false)]
    public class SimOutOrderPosModel : INotifyPropertyChanged
    {
        [ACPropertyInfo(999, nameof(MaterialNo), ConstApp.MaterialNo)]
        public string MaterialNo { get; set; } = "";

        [ACPropertyInfo(999, nameof(MaterialName1), ConstApp.Name)]
        public string MaterialName1 { get; set; } = "";

        [ACPropertyInfo(999, nameof(TargetQuantityUOM), ConstApp.TargetQuantity)]
        public double TargetQuantityUOM { get; set; }

        [ACPropertyInfo(999, nameof(Unit), ConstApp.MDUnit)]
        public string Unit { get; set; } = "";

        [ACPropertyInfo(999, nameof(TargetDeliveryDate), ConstApp.TargetDeliveryDate)]
        public DateTime TargetDeliveryDate { get; set; }

        #region INotifyPropertyChanged
        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        #endregion
    }
}
