public enum UserInputState
{
    None,
    AwaitingDefaultReps,
    AwaitingWorkoutsPerWeek,
    AwaitingExerciseName,
}
public class UserStateService
{
    private readonly Dictionary<long, UserInputState> _userStates = new();

    public void SetState(long userId, UserInputState state)
    {
        _userStates[userId] = state;
    }

    public UserInputState GetState(long userId)
    {
        return _userStates.TryGetValue(userId, out var state) ? state : UserInputState.None;
    }

    public void ResetState(long userId)
    {
        _userStates.Remove(userId);
    }
}