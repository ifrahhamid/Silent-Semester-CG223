namespace SilentSemester.Enemies.FSM
{
    /// <summary>
    /// Lightweight, zero-allocation Finite State Machine driving all Silent Semester enemies.
    /// </summary>
    public class EnemyStateMachine
    {
        public IEnemyState CurrentState { get; private set; }
        public string CurrentStateName => CurrentState != null ? CurrentState.StateName : "None";

        public void ChangeState(IEnemyState nextState)
        {
            if (nextState == null || nextState == CurrentState)
                return;

            CurrentState?.Exit();
            CurrentState = nextState;
            CurrentState.Enter();
        }

        public void Tick()
        {
            CurrentState?.Tick();
        }

        public void Clear()
        {
            CurrentState?.Exit();
            CurrentState = null;
        }
    }
}
