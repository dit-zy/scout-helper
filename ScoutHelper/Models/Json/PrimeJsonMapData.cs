using System.Collections.Generic;

namespace ScoutHelper.Models.Json;

public record PrimeJsonMapData(
	IList<string> Marks,
	IList<PrimeJsonSpawnPoint> Points
);
