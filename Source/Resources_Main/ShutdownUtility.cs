using RimWorld;
using RimWorld.Planet;
using System;
using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace WVC_WorkModes
{

	public enum MechanoidWorkType : byte
	{
		Work,
		Safe,
		Combat,
		Ambush
	}

	public static class ShutdownUtility
	{
		public static void ResetAllStaticCache()
		{
			cachedMechSettings = null;
			ThinkNode_CanShutdown.ResetCache();
			JobGiver_GetEnergy_Charger.ResetCache();
		}

		private static CompMechSettings cachedMechSettings;
		public static CompMechSettings GetMechSettings(this Pawn mech)
		{
			if (cachedMechSettings == null || cachedMechSettings.Mech != mech)
			{
				cachedMechSettings = mech.TryGetComp<CompMechSettings>();
			}
			return cachedMechSettings;
		}

		public static void PasteZonesIntoMap(ref List<MoveableShutdownZone> savedZones, Gravship gravship, Map map, IntVec3 root)
		{
			foreach (MoveableShutdownZone stockpile in savedZones)
			{
				stockpile.TryCreateShutdown(map.zoneManager, root);
			}
			savedZones = new();
		}

		public static void CopyZonesFromMap(Map oldMap, IntVec3 origin, HashSet<IntVec3> engineFloors, Gravship gravship, ref List<MoveableShutdownZone> savedZones)
		{
			savedZones = new();
			for (int num = oldMap.zoneManager.AllZones.Count - 1; num >= 0; num--)
			{
				Zone zone = oldMap.zoneManager.AllZones[num];
				if (zone is Zone_MechanoidShutdown stutdown)
				{
					MoveableShutdownZone moveableShutdown = null;
					foreach (IntVec3 cell in stutdown.Cells)
					{
						if (engineFloors.Contains(cell))
						{
							if (moveableShutdown == null)
							{
								moveableShutdown = new MoveableShutdownZone(gravship, stutdown);
							}
							moveableShutdown.Add(cell - origin);
						}
					}
					if (moveableShutdown != null)
					{
						savedZones.Add(moveableShutdown);
						zone.Delete();
					}
				}
			}
		}

		public static List<RoomRoleDef> ConvertToDefs(this List<string> strings)
		{
			List<RoomRoleDef> list = new();
			List<RoomRoleDef> dataBase = DefDatabase<RoomRoleDef>.AllDefsListForReading;
			foreach (RoomRoleDef room in dataBase)
            {
				if (strings.Contains(room.defName))
                {
					list.Add(room);
				}
            }
			return list;
		}

		public static bool TryGetEnergy(this Pawn pawn, out Need_MechEnergy energy)
		{
			// energy = pawn?.needs?.energy;
			// if (energy == null)
			// {
				// return false;
			// }
			// return true;
			return (energy = pawn?.needs?.energy) != null;
		}

		public static bool InShutdownMode(this Pawn mech)
		{
			// if (CanRecharge(mech, out Need_MechEnergy energy) && energy.IsSelfShutdown)
			// {
				// return true;
			// }
			return TryGetEnergy(mech, out Need_MechEnergy energy) && energy.IsSelfShutdown;
		}

		public static Building GetClosestShutdownSpot(Pawn mech, ThingDef spotDefName, int maxDistance)
		{
			return (Building)GenClosest.ClosestThingReachable(mech.Position, mech.Map, ThingRequest.ForDef(spotDefName), PathEndMode.OnCell, TraverseParms.For(mech), maxDistance, delegate (Thing t)
			{
				return !t.IsForbidden(mech);
			});
		}

		public static bool AnyMechanoidZone(List<Zone> zones)
		{
			for (int i = 0; i < zones.Count; i++)
			{
				if (zones[i] is Zone_MechanoidShutdown)
				{
					return true;
				}
			}
			return false;
		}

		// Pawn Zone Check

		public static bool MechInShutdownZone(Pawn pawn, IntVec3 cell, MechanoidWorkType workModeType)
		{
			Zone zone = GridsUtility.GetZone(cell, pawn.Map);
			if (zone is Zone_MechanoidShutdown shutZone)
			{
				if (MechanoidWorkTypeIsCorrect(shutZone, workModeType, pawn))
				{
					return true;
				}
			}
			return false;
		}

		public static bool MechInShutdownZone(Pawn pawn, IntVec3 cell, List<RoomRoleDef> possibleRooms)
		{
			Room room = GridsUtility.GetRoom(cell, pawn.Map);
			if (possibleRooms.Contains(room.Role))
			{
				return true;
			}
			return false;
		}

		// Zone Searching

		public static bool TryFindRandomMechShutdownZone(List<Zone> zones, Pawn pawn, Map map, MechanoidWorkType workModeType, out IntVec3 result)
		{
			//zones.Shuffle();
			//for (int i = 0; i < zones.Count; i++)
			//{
			//	if (zones[i] is Zone_MechanoidShutdown shutZone && MechanoidWorkTypeIsCorrect(shutZone, workModeType, pawn))
			//	{
			//		if (TryFindRandomMechShutdownZone(shutZone.Cells, pawn, map, out result))
			//		{
			//			return true;
			//		}
			//	}
			//}
			if (zones.TryRandomElement(zone => zone is Zone_MechanoidShutdown shutZone && MechanoidWorkTypeIsCorrect(shutZone, workModeType, pawn), out Zone targetZone))
			{
				if (TryFindRandomMechShutdownZone(targetZone.Cells, pawn, map, out result))
				{
					return true;
				}
			}
			result = pawn.Position;
			return false;
		}

		public static bool TryFindRandomMechShutdownZone(List<IntVec3> targetCells, Pawn pawn, Map map, out IntVec3 result)
		{
			//List<IntVec3> cells = targetCells;
			//cells.Shuffle();
			//foreach (IntVec3 cell in cells)
			//{
			//	if (CanSelfShutdown(cell, pawn, map, false))
			//	{
			//		result = cell;
			//		return true;
			//	}
			//}
			if (targetCells.TryRandomElement(cell => CanSelfShutdown(cell, pawn, map, false), out result))
			{
				return true;
			}
			result = pawn.Position;
			return false;
		}

		// public static bool TryFindAnyMechShutdownZone(List<Zone> zones, Pawn pawn, Map map, MechanoidWorkType workModeType, out IntVec3 result)
		// {
		// for (int i = 0; i < zones.Count; i++)
		// {
		// if (zones[i] is Zone_MechanoidShutdown shutZone && MechanoidWorkTypeIsCorrect(shutZone, workModeType, pawn))
		// {
		// List<IntVec3> cells = shutZone.Cells;
		// for (int j = 0; j < cells.Count; j++)
		// {
		// if (CanSelfShutdown(cells[j], pawn, map, false))
		// {
		// result = cells[j];
		// return true;
		// }
		// }
		// }
		// }
		// result = pawn.Position;
		// return false;
		// }

		// Zone Check

		public static bool MechanoidWorkTypeIsCorrect(Zone_MechanoidShutdown shutZone, MechanoidWorkType workModeType, Pawn mech)
		{
			if ((shutZone.owner?.mechanitor == null || !shutZone.ownerIndexGroup.HasValue) && !MechZoneRestricted(mech))
			{
				return shutZone.MechanoidAllowed(workModeType);
			}
			else
			{
				Pawn overseer = mech.GetOverseer();
				if (overseer == shutZone.owner && shutZone.ownerIndexGroup.Value == overseer.mechanitor.GetControlGroup(mech).Index)
				{
					return true;
				}
			}
			return false;
		}

		public static bool MechZoneRestricted(Pawn mech)
		{
			return mech?.GetMechSettings()?.restrictZoneByGroup == true;
		}

		// Shutdown Check

		public static bool TryFindNearbyMechSelfShutdownSpot(IntVec3 root, Pawn pawn, Map map, out IntVec3 result, bool allowForbidden = false)
		{
			// Cap search radius for mod compatibility (e.g. Combat Extended limits NumCellsInRadius to 119).
			// MaxRadialPatternRadius is a compile-time const and cannot reflect runtime overrides.
			float searchRadius = Math.Min(GenRadial.MaxRadialPatternRadius - 1f, 118f);
			foreach (IntVec3 item in GenRadial.RadialCellsAround(root, searchRadius, useCenter: true))
			{
				if (CanSelfShutdown(item, pawn, map, allowForbidden))
				{
					result = item;
					return true;
				}
			}
			return RCellFinder.TryFindRandomMechSelfShutdownSpot(root, pawn, map, out result, allowForbidden);
		}

		public static bool CanSelfShutdown(IntVec3 c, Pawn pawn, Map map, bool allowForbidden = false)
		{
			if (!c.Standable(map))
			{
				return false;
			}
			if (!pawn.CanReach(c, PathEndMode.OnCell, Danger.Some))
			{
				return false;
			}
			if (!pawn.CanReserve(c))
			{
				return false;
			}
			if (!allowForbidden && c.IsForbidden(pawn))
			{
				return false;
			}
			if (!WVC_MMWM.settings.useCustomShutdownBehavior)
			{
				// Stupidity Culprit
				if (c.GetFirstBuilding(map) != null)
				{
					return false;
				}
			}
			Room room = c.GetRoom(map);
			if (room != null && room.IsPrisonCell)
			{
				return false;
			}
			for (int i = 0; i < GenAdj.CardinalDirections.Length; i++)
			{
				List<Thing> thingList = (c + GenAdj.CardinalDirections[i]).GetThingList(map);
				for (int j = 0; j < thingList.Count; j++)
				{
					if (thingList[j].def.hasInteractionCell && thingList[j].InteractionCell == c)
					{
						return false;
					}
				}
			}
			return true;
		}

	}

}
