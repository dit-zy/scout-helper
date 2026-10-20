using System.Collections.Generic;
using DitzyExtensions.Collection;

namespace ScoutHelper.Models;

public record SirenPatchData(
	IList<SirenMapData> MobOrder,
	IDictionary<uint, IList<SirenSpawnPoint>> Maps
) {
	public static SirenPatchData From(IEnumerable<SirenMapData> mobOrder, IDictionary<uint, IList<SirenSpawnPoint>> maps) =>
		new(mobOrder.AsList(), maps);
}
