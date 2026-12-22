using System;
using System.Collections.Generic;
using System.Linq;
using gip.core.autocomponent;
using gip.core.datamodel;
using gip.mes.datamodel;

namespace gip.mes.facility
{
    public partial class FacilityManager
    {
        /// <summary>
        /// Checks if a facility (e.g. silo) accepts the given material.
        /// A material is accepted if it is the facility's own material or if it is
        /// assigned to the facility via FacilityMaterial.
        /// </summary>
        /// <summary>
        /// Called when a discharging node assigns a material to an empty destination silo at start,
        /// before the actual facility posting is created on completion.
        /// </summary>
        public virtual void OnDischargingFacilityMaterialAssigned(DatabaseApp dbApp, Facility sourceFacility, Facility destinationFacility)
        {
        }

        public virtual bool IsMaterialAcceptedOnFacility(DatabaseApp dbApp, Facility facility, Material material)
        {
            if (facility == null || material == null)
                return true;
            if (facility.MaterialID == material.MaterialID)
                return true;
            return dbApp.FacilityMaterial.Any(c => c.FacilityID == facility.FacilityID && c.MaterialID == material.MaterialID);
        }

        /// <summary>
        /// Validates for all facility/material combinations if the facility accepts the material.
        /// Returns an error message for each violation.
        /// Called by ACProdOrderManager.ValidateStart (CheckOnProduction/CheckAll)
        /// and ACPickingManager.ValidateStart (CheckOnPicking/CheckAll).
        /// </summary>
        public virtual MsgWithDetails ValidateFacilityMaterialAcceptance(DatabaseApp dbApp, IEnumerable<Facility> facilities, IEnumerable<Material> materials, string sourceMethod)
        {
            MsgWithDetails detailMessages = new MsgWithDetails();
            if (facilities == null || materials == null)
                return detailMessages;

            Facility[] facilityList = facilities.Where(c => c != null).Distinct().ToArray();
            if (!facilityList.Any())
                return detailMessages;

            Material[] materialList = materials.Where(c => c != null).Distinct().ToArray();
            if (!materialList.Any())
                return detailMessages;

            Guid[] facilityIDs = facilityList.Select(c => c.FacilityID).ToArray();
            HashSet<Tuple<Guid, Guid>> assignments = new HashSet<Tuple<Guid, Guid>>(dbApp.FacilityMaterial
                .Where(c => facilityIDs.Contains(c.FacilityID))
                .Select(c => new { c.FacilityID, c.MaterialID })
                .AsEnumerable()
                .Select(c => Tuple.Create(c.FacilityID, c.MaterialID)));

            foreach (Facility facility in facilityList)
            {
                if (facility.MaterialID.HasValue == false)
                    continue;

                foreach (Material material in materialList)
                {
                    bool accepted = facility.MaterialID == material.MaterialID
                        || assignments.Contains(Tuple.Create(facility.FacilityID, material.MaterialID));
                    if (!accepted)
                    {
                        // Error50800: Material {0} {1} is not assigned to facility {2} {3}. The material is not accepted on this facility.
                        detailMessages.AddDetailMessage(new Msg(this, eMsgLevel.Error, nameof(FacilityManager), sourceMethod, 10, "Error50800",
                            material.MaterialNo, material.MaterialName1, facility.FacilityNo, facility.FacilityName));
                    }
                }
            }
            return detailMessages;
        }
    }
}
