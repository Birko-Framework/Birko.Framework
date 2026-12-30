namespace Birko.Workflow.Definition;

public sealed class WorkflowBuilder<TData>
{
    private readonly string _name;
    private string? _initialState;
    private readonly List<StateBuilder<TData>> _stateBuilders = new();
    private readonly List<TransitionBuilder<TData>> _transitionBuilders = new();

    public WorkflowBuilder(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Workflow name cannot be null or empty.", nameof(name));
        }
        _name = name;
    }

    public WorkflowBuilder<TData> InitialState(string state)
    {
        // TASK-179, SH-L374: refused here, as State() and Transition() refuse a blank name; it surfaced at Build() as
        // "InitialState must be set", which contradicted the call that set it.
        if (string.IsNullOrWhiteSpace(state))
        {
            throw new ArgumentException("Initial state cannot be null or empty.", nameof(state));
        }
        _initialState = state;
        return this;
    }

    public StateBuilder<TData> State(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("State name cannot be null or empty.", nameof(name));
        }

        var builder = new StateBuilder<TData>(this, name);
        _stateBuilders.Add(builder);
        return builder;
    }

    public TransitionBuilder<TData> Transition(string trigger, string fromState, string toState)
    {
        if (string.IsNullOrWhiteSpace(trigger))
        {
            throw new ArgumentException("Trigger cannot be null or empty.", nameof(trigger));
        }
        if (string.IsNullOrWhiteSpace(fromState))
        {
            throw new ArgumentException("FromState cannot be null or empty.", nameof(fromState));
        }
        if (string.IsNullOrWhiteSpace(toState))
        {
            throw new ArgumentException("ToState cannot be null or empty.", nameof(toState));
        }

        var builder = new TransitionBuilder<TData>(this, trigger, fromState, toState);
        _transitionBuilders.Add(builder);
        return builder;
    }

    public WorkflowDefinition<TData> Build()
    {
        if (_initialState == null)
        {
            throw new InvalidOperationException("InitialState must be set before building.");
        }

        var states = _stateBuilders.Select(b => b.Build()).ToList();
        var stateNames = new HashSet<string>(states.Select(s => s.Name));

        // SH-M417: a state declared twice is refused. The engine reads the first declaration, so the second's entry and
        // exit actions and its IsFinal never took effect.
        var duplicate = states.GroupBy(s => s.Name).FirstOrDefault(g => g.Count() > 1);
        if (duplicate != null)
        {
            throw new InvalidOperationException($"State '{duplicate.Key}' is declared more than once.");
        }

        if (!stateNames.Contains(_initialState))
        {
            throw new InvalidOperationException($"InitialState '{_initialState}' is not defined as a state.");
        }

        var initialStateDef = states.First(s => s.Name == _initialState);
        if (initialStateDef.IsFinal)
        {
            throw new InvalidOperationException($"InitialState '{_initialState}' cannot be a final state.");
        }

        var transitions = _transitionBuilders.Select(b => b.Build()).ToList();

        foreach (var transition in transitions)
        {
            if (!stateNames.Contains(transition.FromState))
            {
                throw new InvalidOperationException($"Transition trigger '{transition.Trigger}' references undefined FromState '{transition.FromState}'.");
            }
            if (!stateNames.Contains(transition.ToState))
            {
                throw new InvalidOperationException($"Transition trigger '{transition.Trigger}' references undefined ToState '{transition.ToState}'.");
            }
            // TASK-179, SH-L387: an instance in a final state is Completed and accepts no trigger, so a transition out of one
            // could never fire, while GetPermittedTriggers on the definition listed it.
            if (states.First(s => s.Name == transition.FromState).IsFinal)
            {
                throw new InvalidOperationException($"Transition trigger '{transition.Trigger}' leaves final state '{transition.FromState}', so it could never fire.");
            }
        }

        return new WorkflowDefinition<TData>(_name, _initialState, states, transitions);
    }
}
