namespace SilentSemester.Enemies.FSM
{
    /// <summary>
    /// Contract for every Enemy Finite State Machine (FSM) state.
    /// </summary>
    public interface IEnemyState
    {
        string StateName { get; }
        void Enter();
        void Tick();
        void Exit();
    }
}
