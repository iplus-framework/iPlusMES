using System;
using System.Collections.Generic;

namespace gip.mes.facility
{
    /// <summary>
    /// Test-data read model: generated [MRP-SIM] OutOrder for the OutOrders tab
    /// (mrp-playground P1).
    /// </summary>
    public class SimOutOrderModel
    {
        public Guid OutOrderID { get; set; }
        public string OutOrderNo { get; set; } = "";
        public string CustomerName { get; set; } = "";
        public DateTime TargetDeliveryDate { get; set; }
        public int PosCount { get; set; }
        public List<SimOutOrderPosModel> Positions { get; set; } = new List<SimOutOrderPosModel>();
    }

    /// <summary>One position line of a [MRP-SIM] OutOrder.</summary>
    public class SimOutOrderPosModel
    {
        public string MaterialNo { get; set; } = "";
        public string MaterialName1 { get; set; } = "";
        public double TargetQuantityUOM { get; set; }
        public string Unit { get; set; } = "";
        public DateTime TargetDeliveryDate { get; set; }
    }
}
