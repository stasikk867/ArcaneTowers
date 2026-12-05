
using System;

public interface IUnitCardSpawner
{
    // Вартість задається карткою в CardDeckManager,
    // щоб UI і реальне списання енергії завжди збігалися.
    int EnergyCost { get; set; }

    bool BeginCardPlacement(Action onSuccess, Action onCancelled);
}
