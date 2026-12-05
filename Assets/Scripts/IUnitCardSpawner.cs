
using System;

public interface IUnitCardSpawner
{
    bool BeginCardPlacement(Action onSuccess, Action onCancelled);
}
