
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Events;

public class CardDeckManager : MonoBehaviour
{
    [Serializable]
    public class Card
    {
        public string cardName;
        public int energyCost;
        public Button button;
        public TMP_Text cardText;
        public UnityEvent action;

        // Для нових карт, створених з коду (CardLibrary), замість UnityEvent.
        [NonSerialized] public string id;
        [NonSerialized] public IUnitCardSpawner runtimeSpawner;
        [NonSerialized] public string runtimeSpell;

        public bool IsRuntime => runtimeSpawner != null || !string.IsNullOrEmpty(runtimeSpell);
    }

    [Header("Deck Settings")]
    public EnergySystem energySystem;
    public List<Card> cards = new List<Card>();
    public int availableCards = 4;

    private bool actionInProgress;

    // Для інтерфейсу: чи зараз вибирається місце / ціль для карти.
    public bool IsBusy => actionInProgress;
    // NonSerialized: інакше Unity створює "порожню" картку замість null.
    [NonSerialized] private Card pendingCard;
    public Card PendingCard => pendingCard;

    // Початкові 6 карт зі сцени (для екрана вибору колоди).
    [NonSerialized] public List<Card> OriginalCards;

    private void Awake()
    {
        OriginalCards = new List<Card>(cards);
    }

    // Замінює колоду (вибір колоди в меню) і заново підключає кнопки.
    public void ReplaceCards(List<Card> newCards)
    {
        if (newCards == null || newCards.Count != 6) return;

        cards = newCards;
        actionInProgress = false;
        pendingCard = null;

        foreach (Card card in cards)
        {
            if (card.button == null) continue;
            SyncCardCost(card);
            Card captured = card;
            card.button.onClick.RemoveAllListeners();
            card.button.onClick.AddListener(() => UseCard(captured));
        }

        RefreshDeck();
    }

    private void Start()
    {
        if (energySystem == null)
        {
            Debug.LogError("CardDeckManager: EnergySystem is missing!");
            return;
        }

        if (cards.Count != 6)
        {
            Debug.LogError("Deck must contain exactly 6 cards!");
            return;
        }

        foreach (Card card in cards)
        {
            if (card.button == null)
            {
                // Нові карти не мають кнопки на сцені — ними керує HUD.
                if (!card.IsRuntime)
                    Debug.LogError("Missing button for card: " + card.cardName);
                continue;
            }

            SyncCardCost(card);

            Card capturedCard = card;

            card.button.onClick.RemoveAllListeners();

            card.button.onClick.AddListener(
                () => UseCard(capturedCard)
            );
        }

        RefreshDeck();
    }

    // Використання карти з інтерфейсу (HUD, клавіші 1–4).
    public void PlayCard(Card card)
    {
        UseCard(card);
    }

    private void UseCard(Card selectedCard)
    {
        if (actionInProgress)
        {
            Debug.Log("Спочатку завершіть поточну дію!");
            return;
        }

        int index = cards.IndexOf(selectedCard);

        if (index < 0 || index >= availableCards)
            return;

        // НОВІ КАРТИ (Маг, Вогняний дух, Крижана буря)
        if (selectedCard.IsRuntime)
        {
            if (energySystem.currentEnergy < selectedCard.energyCost)
                return;

            actionInProgress = true;
            pendingCard = selectedCard;

            if (!string.IsNullOrEmpty(selectedCard.runtimeSpell))
            {
                SpellController spells = FindAnyObjectByType<SpellController>();
                if (spells == null) { CancelCardAction(); return; }

                spells.BeginCardSpellById(selectedCard.runtimeSpell,
                    () => CompleteCardUse(selectedCard), CancelCardAction);
                return;
            }

            bool ok = selectedCard.runtimeSpawner.BeginCardPlacement(
                () => CompleteCardUse(selectedCard), CancelCardAction);

            if (!ok) { actionInProgress = false; pendingCard = null; }
            return;
        }

        if (selectedCard.action == null ||
            selectedCard.action.GetPersistentEventCount() == 0)
        {
            Debug.LogWarning(
                "No action assigned to " + selectedCard.cardName
            );
            return;
        }

        if (energySystem.currentEnergy < selectedCard.energyCost)
        {
            Debug.Log(
                "Недостатньо енергії для " + selectedCard.cardName
            );
            return;
        }

        string methodName =
            selectedCard.action.GetPersistentMethodName(0);

        Debug.Log(
            "Вибрана картка: " + selectedCard.cardName +
            " | Метод: " + methodName
        );

        // FIREBALL І HEALING
        if (methodName == "SelectFireball" ||
            methodName == "SelectHealing")
        {
            SpellController spellController =
                GetSpellController(selectedCard);

            if (spellController == null)
            {
                Debug.LogError("SpellController не знайдено!");
                return;
            }

            bool isFireball = methodName == "SelectFireball";

            actionInProgress = true;
            pendingCard = selectedCard;

            spellController.BeginCardSpell(
                isFireball,
                () => CompleteCardUse(selectedCard),
                CancelCardAction
            );

            return;
        }

        // WARRIOR, ARCHER, GOLEM, DRONE
        IUnitCardSpawner unitSpawner =
            GetUnitCardSpawner(selectedCard);

        if (unitSpawner != null)
        {
            actionInProgress = true;
            pendingCard = selectedCard;

            bool started = unitSpawner.BeginCardPlacement(
                () => CompleteCardUse(selectedCard),
                CancelCardAction
            );

            if (!started)
            {
                actionInProgress = false;
                pendingCard = null;
            }

            return;
        }

        // Резервний варіант
        float energyBefore = energySystem.currentEnergy;

        selectedCard.action.Invoke();

        float energySpent =
            energyBefore - energySystem.currentEnergy;

        if (energySpent >= selectedCard.energyCost - 0.001f)
        {
            CompleteCardUse(selectedCard);
        }
        else
        {
            Debug.Log(
                "Картка не була використана: " +
                selectedCard.cardName
            );
        }
    }

    // Вартість на картці — головна. Передаємо її спавнеру
    // або заклинанню, щоб не було розбіжностей (раніше Воїн
    // показував 3, а списував 4; Дрон показував 4, а списував 3).
    private void SyncCardCost(Card card)
    {
        if (card.action == null ||
            card.action.GetPersistentEventCount() == 0)
            return;

        string methodName = card.action.GetPersistentMethodName(0);

        if (methodName == "SelectFireball" || methodName == "SelectHealing")
        {
            SpellController spell = GetSpellController(card);

            if (spell == null)
                return;

            if (methodName == "SelectFireball")
                spell.fireballCost = card.energyCost;
            else
                spell.healingCost = card.energyCost;

            return;
        }

        IUnitCardSpawner spawner = GetUnitCardSpawner(card);

        if (spawner != null)
            spawner.EnergyCost = card.energyCost;
    }

    private SpellController GetSpellController(Card card)
    {
        UnityEngine.Object target =
            card.action.GetPersistentTarget(0);

        if (target is SpellController controller)
            return controller;

        if (target is GameObject targetObject)
            return targetObject.GetComponent<SpellController>();

        if (target is Component targetComponent)
            return targetComponent.GetComponent<SpellController>();

        return null;
    }

    private IUnitCardSpawner GetUnitCardSpawner(Card card)
    {
        UnityEngine.Object target =
            card.action.GetPersistentTarget(0);

        if (target is IUnitCardSpawner spawner)
            return spawner;

        if (target is GameObject targetObject)
            return targetObject.GetComponent<IUnitCardSpawner>();

        if (target is Component targetComponent)
            return targetComponent.GetComponent<IUnitCardSpawner>();

        return null;
    }

    public void CompleteCardUse(Card card)
    {
        int index = cards.IndexOf(card);

        if (index < 0)
            return;

        cards.RemoveAt(index);
        cards.Add(card);

        actionInProgress = false;
        pendingCard = null;

        RefreshDeck();

        Debug.Log("Картку використано: " + card.cardName);
    }

    public void CancelCardAction()
    {
        actionInProgress = false;
        pendingCard = null;

        Debug.Log("Дію картки скасовано.");
    }

    private void RefreshDeck()
    {
        for (int i = 0; i < cards.Count; i++)
        {
            Card card = cards[i];

            if (card.button == null)
                continue;

            card.button.gameObject.SetActive(i < availableCards);

            if (card.cardText != null)
            {
                card.cardText.text =
                    card.cardName + " (" + card.energyCost + ")";
            }
        }
    }
}
