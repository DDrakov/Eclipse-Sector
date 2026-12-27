namespace Content.Client.Players.PlayTimeTracking;

public sealed partial class JobRequirementsManager
{
    /// <summary>
    /// Replaces the local player's playtime, for the role editor, which has no server to send it.
    /// </summary>
    /// <remarks>
    /// Only changes what this client displays. A server checks its own numbers.
    /// </remarks>
    public void SetPlayTimes(IReadOnlyDictionary<string, TimeSpan> playTimes)
    {
        _roles.Clear();
        foreach (var (tracker, time) in playTimes)
        {
            _roles[tracker] = time;
        }

        Updated?.Invoke();
    }
}
