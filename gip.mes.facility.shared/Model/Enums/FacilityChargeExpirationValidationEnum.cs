using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Text;
using gip.core.datamodel;

namespace gip.mes.facility
{
    [DataContract]
#if NETFRAMEWORK
    [ACSerializeableInfo]
    [ACClassInfo(Const.PackName_VarioFacility, "en{'Expiration validation of lots'}de{'Verfallsvalidierung von Losen'}", Global.ACKinds.TACEnum)]
#endif
    public enum FacilityChargeExpirationValidationEnum : short
    {
        [EnumMember]
        None = 0,
        [EnumMember]
        Warning = 10,
        [EnumMember]
        Prohibited = 20
    }
}
