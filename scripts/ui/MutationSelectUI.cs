using Godot;
using ShiftingArena.Actors.Player;
using ShiftingArena.Combat;
using ShiftingArena.Run;

namespace ShiftingArena.Ui;

public partial class MutationSelectUI : ColorRect
{
    private const float InputLockSeconds = 0.15f;

    private RunController _runController = null!;
    private PlayerController _player = null!;
    private ColorRect _abandonConfirm = null!;
    private Button[] _cards = [];
    private MutationDefinition[] _mutations = [];
    private int _focusIndex;
    private bool _confirmingAbandon;
    private float _inputLockRemaining;

    internal int FocusIndex => _focusIndex;
    internal bool IsConfirmingAbandon => _confirmingAbandon;

    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready()
    {
        _runController = GetNode<RunController>("../../RunController");
        _player = GetNode<PlayerController>("../../Player");
        _abandonConfirm = GetNode<ColorRect>("AbandonConfirm");
        _mutations = MutationCatalog.LoadOrdered();

        _cards =
        [
            GetNode<Button>("Card0"),
            GetNode<Button>("Card1"),
            GetNode<Button>("Card2"),
        ];

        for (var i = 0; i < _cards.Length; i++)
        {
            var index = i;
            _cards[i].Pressed += () => ConfirmSelection(index);
            if (i < _mutations.Length)
            {
                _cards[i].GetNode<Label>("Name").Text = _mutations[i].DisplayName.ToUpperInvariant();
                _cards[i].GetNode<Label>("Description").Text = _mutations[i].Description;
            }
        }

        SetFocusIndex(0);
        _abandonConfirm.Visible = false;
        Visible = false;
    }

    public override void _PhysicsProcess(double delta)
    {
        var isActive = _runController.CurrentPhase == RunPhase.Mutation1;
        Visible = isActive;
        if (!isActive)
        {
            _confirmingAbandon = false;
            _abandonConfirm.Visible = false;
            return;
        }

        if (_inputLockRemaining > 0.0f)
        {
            _inputLockRemaining -= (float)delta;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_runController.CurrentPhase != RunPhase.Mutation1 || _inputLockRemaining > 0.0f)
        {
            return;
        }

        if (_confirmingAbandon)
        {
            if (IsConfirm(@event))
            {
                Lock();
                _runController.RequestAbandon();
            }
            else if (IsCancel(@event))
            {
                Lock();
                _confirmingAbandon = false;
                _abandonConfirm.Visible = false;
            }
            return;
        }

        if (IsCancel(@event))
        {
            Lock();
            _confirmingAbandon = true;
            _abandonConfirm.Visible = true;
            return;
        }

        if (@event.IsActionPressed("move_left") || @event.IsActionPressed("ui_left"))
        {
            Lock();
            SetFocusIndex((_focusIndex + _cards.Length - 1) % _cards.Length);
            return;
        }

        if (@event.IsActionPressed("move_right") || @event.IsActionPressed("ui_right"))
        {
            Lock();
            SetFocusIndex((_focusIndex + 1) % _cards.Length);
            return;
        }

        if (IsConfirm(@event))
        {
            Lock();
            ConfirmSelection(_focusIndex);
        }
    }

    internal void ConfirmSelection(int index)
    {
        if (index < 0 || index >= _mutations.Length)
        {
            return;
        }

        _player.SetMutation(_mutations[index].Id);
        _runController.RequestMutationSelected();
    }

    private void SetFocusIndex(int index)
    {
        _focusIndex = index;
        for (var i = 0; i < _cards.Length; i++)
        {
            _cards[i].Modulate = i == index
                ? new Color(1.0f, 1.0f, 1.0f, 1.0f)
                : new Color(0.62f, 0.62f, 0.68f, 1.0f);
        }
        _cards[index].GrabFocus();
    }

    private void Lock()
    {
        _inputLockRemaining = InputLockSeconds;
    }

    private static bool IsConfirm(InputEvent @event)
    {
        return @event.IsActionPressed("ui_accept") || @event.IsActionPressed("interact");
    }

    private static bool IsCancel(InputEvent @event)
    {
        return @event.IsActionPressed("pause") || @event.IsActionPressed("ui_cancel");
    }
}
