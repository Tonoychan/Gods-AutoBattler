using Xunit;

namespace BattleSim.Tests;

/// <summary>Shared <see cref="SimRng"/> static state — run battle sim tests one at a time.</summary>
[CollectionDefinition("BattleSim", DisableParallelization = true)]
public sealed class BattleSimTestCollection;