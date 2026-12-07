
using System.Collections.Generic;
using UnityEngine;

public class UnitTeam : MonoBehaviour
{
    [Header("Team")]
    public bool isPlayerUnit = true;

    [Header("Unit Type")]
    public bool isFlying = false;

    // Реєстр усіх юнітів на полі. Швидше за FindObjectsByType, який
    // раніше викликався кожним юнітом щокадру й гальмував гру наприкінці матчу.
    private static readonly List<UnitTeam> all = new List<UnitTeam>();

    public static UnitTeam[] Snapshot() => all.ToArray();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => all.Clear();

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);
}
