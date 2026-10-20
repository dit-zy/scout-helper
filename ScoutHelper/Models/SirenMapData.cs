using System.Collections.Generic;
using DitzyExtensions.Collection;

namespace ScoutHelper.Models;

public record SirenMapData(
	uint MapId,
	IList<uint> Mobs
) {
	public static SirenMapData From(uint mapId, IEnumerable<uint> mobs) =>
		new(mapId, mobs.AsList());
}
