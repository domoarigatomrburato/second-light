namespace SecondLight.Core.Storage;

/// <summary>What a drive named after a full-drive failure holds.</summary>
[Flags]
public enum DriveRoles
{
    None = 0,

    FailedWrite = 1,

    Game = 2,

    Cache = 4,
}

/// <summary>One drive involved in a full-drive failure, with its free space and what it holds.</summary>
public sealed record DrivePlace(DriveSpace Drive, DriveRoles Roles);
