using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace CityGame.Shop
{
    /// <summary>
    /// A server-controlled shopper. Walks in, takes 1-4 random goods within a 15 euro budget, waits at the
    /// counter up to 30 s for a cashier, pays by card once scanned, then walks back to the street and
    /// disappears where no player can see it. Clients only see its NetworkTransform.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class NpcCustomer : NetworkBehaviour
    {
        private const float ArriveDistance = 0.35f;
        private const float PickPause = 1.0f;
        private const float CounterWaitSeconds = 30f;
        private const float ScanWaitSeconds = 60f;
        private const float RetryInterval = 1f;
        private const float MaxLifetime = 300f;
        private const float LeaveTimeout = 90f;
        private const float SightMargin = 10f;

        private enum Phase
        {
            WalkIn,
            Shopping,
            ToCounter,
            AtCounter,
            Leaving
        }

        private NavMeshAgent agent;
        private ShopController shop;
        private NpcSpawner spawner;
        private Transform counterSpot;
        private readonly List<int> shoppingList = new List<int>();
        private int listIndex;
        private Phase phase;
        private float phaseTime;
        private float lifeTime;
        private float retryTimer;
        private bool placed;
        private bool scanStarted;
        private System.Random random;

        /// <summary>Server: the id this NPC uses as a shop customer.</summary>
        public ulong CustomerId => ShopRules.NpcCustomerId(NetworkObjectId);

        /// <summary>Server: current step, for tests and debugging.</summary>
        public string PhaseName => phase.ToString();

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
        }

        /// <summary>Server: called by the spawner right after spawning.</summary>
        public void Begin(ShopController shopController, NpcSpawner owner, Transform counterStandSpot, int seed)
        {
            shop = shopController;
            spawner = owner;
            counterSpot = counterStandSpot;
            random = new System.Random(seed);
            ShopDoors.ExtraOpeners.Add(transform);
            phase = Phase.WalkIn;
            phaseTime = 0f;
            GoTo(shop.transform.TransformPoint(new Vector3(0f, 0.15f, 2.2f)));
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                // Only the server walks the NPC; clients follow the synced transform.
                agent.enabled = false;
            }
        }

        public override void OnNetworkDespawn()
        {
            ShopDoors.ExtraOpeners.Remove(transform);
            if (IsServer && shop != null && shop.IsSpawned)
            {
                shop.ServerReturnAll(CustomerId);
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || shop == null)
            {
                return;
            }
            float deltaTime = Time.deltaTime;
            phaseTime += deltaTime;
            lifeTime += deltaTime;
            if (lifeTime > MaxLifetime && phase != Phase.Leaving)
            {
                StartLeaving();
            }

            switch (phase)
            {
                case Phase.WalkIn:
                    if (Arrived())
                    {
                        MakeShoppingList();
                    }
                    break;
                case Phase.Shopping:
                    UpdateShopping();
                    break;
                case Phase.ToCounter:
                    if (Arrived())
                    {
                        SetPhase(Phase.AtCounter);
                        retryTimer = 0f;
                    }
                    break;
                case Phase.AtCounter:
                    UpdateAtCounter(deltaTime);
                    break;
                case Phase.Leaving:
                    UpdateLeaving();
                    break;
            }
        }

        private void MakeShoppingList()
        {
            List<ShelfOffer> offers = new List<ShelfOffer>();
            for (int slot = 0; slot < shop.SlotCount; slot++)
            {
                SlotState state = shop.GetSlot(slot);
                if (state.count > 0 && state.item != ItemCatalog.None)
                {
                    offers.Add(new ShelfOffer(slot, state.count, state.price));
                }
            }
            shoppingList.Clear();
            shoppingList.AddRange(ShopRules.PickNpcGoods(offers, ShopRules.NpcBudgetCents, random));
            listIndex = 0;
            if (shoppingList.Count == 0)
            {
                StartLeaving();
                return;
            }
            SetPhase(Phase.Shopping);
            GoToSlot(shoppingList[0]);
        }

        private void UpdateShopping()
        {
            if (!Arrived())
            {
                return;
            }
            if (phaseTime < PickPause)
            {
                return;
            }
            shop.ServerTakeItem(CustomerId, shoppingList[listIndex]);
            listIndex++;
            if (listIndex < shoppingList.Count)
            {
                SetPhase(Phase.Shopping);
                GoToSlot(shoppingList[listIndex]);
                return;
            }
            if (shop.CountItems(CustomerId) == 0)
            {
                StartLeaving();
                return;
            }
            SetPhase(Phase.ToCounter);
            GoTo(counterSpot.position);
        }

        private void UpdateAtCounter(float deltaTime)
        {
            if (shop.ReadyToPay(CustomerId) && shop.CashierOnDuty)
            {
                shop.ServerPay(CustomerId, Wallets.External, MoneyKind.Bank);
                StartLeaving();
                return;
            }

            retryTimer -= deltaTime;
            if (!placed && retryTimer <= 0f)
            {
                retryTimer = RetryInterval;
                placed = shop.CounterCustomer == ShopController.NoClient && shop.ServerPlaceOnCounter(CustomerId);
            }
            if (placed && !scanStarted && shop.CountItems(CustomerId, BasketState.Scanned) > 0)
            {
                scanStarted = true;
            }

            float limit = scanStarted ? CounterWaitSeconds + ScanWaitSeconds : CounterWaitSeconds;
            if (phaseTime > limit)
            {
                // Nobody served us: everything goes back on the shelves and we leave.
                shop.ServerReturnAll(CustomerId);
                StartLeaving();
            }
        }

        private void StartLeaving()
        {
            shop.ServerReturnAll(CustomerId);
            SetPhase(Phase.Leaving);
            GoTo(spawner.PickExitPoint(transform.position));
        }

        private void UpdateLeaving()
        {
            if (phaseTime > LeaveTimeout)
            {
                Despawn();
                return;
            }
            if (!Arrived())
            {
                return;
            }
            Bounds body = new Bounds(transform.position + Vector3.up * 0.9f, new Vector3(1f, 2f, 1f));
            if (!PlayerSight.AnyPlayerSees(body, SightMargin))
            {
                Despawn();
                return;
            }
            // Someone is watching this corner: walk on to another hidden street point.
            GoTo(spawner.PickExitPoint(transform.position));
        }

        private void Despawn()
        {
            spawner.OnNpcGone(this);
            NetworkObject.Despawn(true);
        }

        private void GoToSlot(int slot)
        {
            Transform anchor = shop.SlotAnchor(slot);
            Vector3 stand = anchor.position + anchor.forward * 0.8f;
            stand.y = shop.transform.position.y + 0.15f;
            GoTo(stand);
        }

        private void GoTo(Vector3 destination)
        {
            if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                destination = hit.position;
            }
            agent.SetDestination(destination);
        }

        private bool Arrived()
        {
            // A fresh destination needs a moment before remainingDistance means anything.
            return phaseTime > 0.25f && !agent.pathPending && agent.remainingDistance <= ArriveDistance + agent.stoppingDistance;
        }

        private void SetPhase(Phase next)
        {
            phase = next;
            phaseTime = 0f;
        }
    }
}
