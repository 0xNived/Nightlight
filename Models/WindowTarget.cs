namespace Nightlight.Models;

internal sealed record WindowTarget(
    nint Handle,
    string Title,
    string ProcessName,
    string? ExecutablePath);
