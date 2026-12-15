#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using CityGame.Characters;
using CityGame.Server;

namespace CityGame.Network.Server
{
    /// <summary>The online server's character persistence: every change becomes one CharacterJob in the current frame.</summary>
    public sealed class CharacterSaver : ICharacterPersistence
    {
        private readonly WriteQueue queue;

        public CharacterSaver(WriteQueue queue)
        {
            this.queue = queue;
        }

        public void Store(long accountId, CharacterChange change)
        {
            queue.Add(ToJob(accountId, change));
        }

        public static CharacterJob ToJob(long accountId, CharacterChange change)
        {
            CharacterJob job = new CharacterJob
            {
                accountId = accountId, state = change.state, startingGrant = change.startingGrant, history = change.history,
                newCard = change.newCard, cardLost = change.cardLost, invalidateCard = change.invalidateCard, delete = change.delete
            };
            if (change.money != null)
            {
                job.money = new MoneyJob
                {
                    from = change.money.from, fromKind = change.money.fromKind, to = change.money.to, toKind = change.money.toKind,
                    amountCents = change.money.amountCents, reason = change.money.reason, at = job.at
                };
            }
            return job;
        }
    }
}
#endif
