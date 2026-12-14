using static DitzyExtensions.MathUtils;

namespace ScoutHelper.Models.Json;

public record PrimeJsonSpawnPoint(
	uint Id,
	float X,
	float Y
) {
	public PrimeSpawnPoint ToSpawnPoint() => new(Id, V2(X, Y));
}
