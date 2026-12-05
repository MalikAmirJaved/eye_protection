namespace EyeProtection.Services.Platform;

public interface IInputBlocker : IDisposable
{
    bool IsSupported { get; }
    bool IsActive { get; }
    string? Warning { get; }
    void Activate();
    void Deactivate();
}
