using System;
using System.Collections.Generic;
using CityGame.Characters;

namespace CityGame.Server
{
    /// <summary>Characters, name history, ID cards and the starting-money guard of the -nodb store.</summary>
    public sealed partial class MemoryStore
    {
        /// <summary>
        /// Self-tests: makes an account look like one that existed before character creation (as migration 002 does for
        /// the real database): it already had its money, so it never gets the starting money.
        /// </summary>
        public void MarkAsOlderAccount(long accountId, long cashCents, long bankCents)
        {
            lock (gate)
            {
                Account account = byId[accountId];
                account.startingGrant = true;
                account.player.cashCents = cashCents;
                account.player.bankCents = bankCents;
            }
        }

        /// <summary>Self-tests: the next CharacterJob fails after its first step, like a database that breaks halfway.</summary>
        public volatile bool FailNextCharacterJob;

        private static CharacterRecord StoredCharacter(Account account)
        {
            CharacterRecord copy = account.character.Copy();
            copy.startingMoneyGiven = account.startingGrant;
            copy.card = account.cards.Count > 0 ? account.cards[account.cards.Count - 1].Copy() : null;
            return copy;
        }

        public HashSet<string> LoadCitizenNumbers()
        {
            Ping();
            lock (gate)
            {
                HashSet<string> numbers = new HashSet<string>(StringComparer.Ordinal);
                foreach (Account account in byId.Values)
                {
                    if (!string.IsNullOrEmpty(account.character.citizenNumber))
                    {
                        numbers.Add(account.character.citizenNumber);
                    }
                    for (int i = 0; i < account.history.Count; i++)
                    {
                        numbers.Add(account.history[i].citizenNumber);
                    }
                }
                return numbers;
            }
        }

        public CharacterInfo LoadCharacterInfo(string username)
        {
            Ping();
            lock (gate)
            {
                if (!byName.TryGetValue(username.ToLowerInvariant(), out Account account))
                {
                    return null;
                }
                CharacterInfo info = new CharacterInfo
                {
                    accountId = account.record.id, username = account.record.username, character = StoredCharacter(account),
                    cashCents = account.player.cashCents, bankCents = account.player.bankCents
                };
                for (int i = 0; i < account.history.Count; i++)
                {
                    NameHistoryEntry h = account.history[i];
                    info.history.Add(new NameHistoryEntry
                    {
                        citizenNumber = h.citizenNumber, firstName = h.firstName, lastName = h.lastName, reason = h.reason, changedBy = h.changedBy, atUtc = h.atUtc
                    });
                }
                return info;
            }
        }

        public List<CharacterInfo> FindCharacters(string name)
        {
            Ping();
            lock (gate)
            {
                List<CharacterInfo> found = new List<CharacterInfo>();
                foreach (Account account in byId.Values)
                {
                    if (CharacterInfo.IsCalled(account.record.username, account.character, name))
                    {
                        found.Add(new CharacterInfo
                        {
                            accountId = account.record.id, username = account.record.username, character = StoredCharacter(account),
                            cashCents = account.player.cashCents, bankCents = account.player.bankCents
                        });
                    }
                }
                return found;
            }
        }

        /// <summary>Applies one CharacterJob and returns how to undo it (for a failed batch).</summary>
        private Action ApplyCharacter(CharacterJob job)
        {
            Account account = byId[job.accountId];
            CharacterRecord before = account.character.Copy();
            int historyBefore = account.history.Count;
            List<IdCardRecord> cardsBefore = new List<IdCardRecord>();
            for (int i = 0; i < account.cards.Count; i++)
            {
                cardsBefore.Add(account.cards[i].Copy());
            }
            bool grantBefore = account.startingGrant;
            bool moneyMoved = false;
            Action undo = () =>
            {
                if (moneyMoved)
                {
                    UndoMoney(job.money);
                    moneyMoved = false;
                }
                account.character = before;
                account.history.RemoveRange(historyBefore, account.history.Count - historyBefore);
                account.cards = cardsBefore;
                account.startingGrant = grantBefore;
            };
            try
            {
                if (job.startingGrant)
                {
                    if (account.startingGrant)
                    {
                        throw new InvalidOperationException("The starting money was already given to account " + job.accountId + ".");
                    }
                    account.startingGrant = true;
                }
                if (FailNextCharacterJob)
                {
                    FailNextCharacterJob = false;
                    throw new InvalidOperationException("Test: the store broke halfway through a character change.");
                }
                if (job.delete)
                {
                    account.character = new CharacterRecord { looks = account.character.looks };
                    MarkCards(account, IdCardStatus.Valid, IdCardStatus.Replaced);
                }
                if (job.state != null)
                {
                    if (!string.IsNullOrEmpty(job.state.citizenNumber) && NumberUsedByOther(job.accountId, job.state.citizenNumber))
                    {
                        throw new InvalidOperationException("Duplicate citizen number " + job.state.citizenNumber + ".");
                    }
                    CharacterRecord stored = job.state.Copy();
                    stored.card = null;
                    stored.createdAtUtc = account.character.createdAtUtc ?? job.at;
                    account.character = stored;
                }
                if (job.history != null)
                {
                    account.history.Add(new NameHistoryEntry
                    {
                        citizenNumber = job.history.citizenNumber, firstName = job.history.firstName, lastName = job.history.lastName,
                        reason = job.history.reason, changedBy = job.history.changedBy, atUtc = job.at
                    });
                }
                if (job.newCard != null)
                {
                    MarkCards(account, IdCardStatus.Valid, IdCardStatus.Replaced);
                    IdCardRecord card = job.newCard.Copy();
                    card.status = IdCardStatus.Valid;
                    account.cards.Add(card);
                }
                else if (job.invalidateCard)
                {
                    MarkCards(account, IdCardStatus.Valid, IdCardStatus.Replaced);
                }
                else if (job.cardLost)
                {
                    MarkCards(account, IdCardStatus.Valid, IdCardStatus.Lost);
                }
                if (job.money != null)
                {
                    ApplyJob(job.money);
                    moneyMoved = true;
                }
            }
            catch (Exception)
            {
                undo();
                throw;
            }
            return undo;
        }

        private bool NumberUsedByOther(long accountId, string number)
        {
            foreach (Account other in byId.Values)
            {
                if (other.record.id != accountId && other.character.citizenNumber == number)
                {
                    return true;
                }
            }
            return false;
        }

        private static void MarkCards(Account account, IdCardStatus from, IdCardStatus to)
        {
            for (int i = 0; i < account.cards.Count; i++)
            {
                if (account.cards[i].status == from)
                {
                    account.cards[i].status = to;
                }
            }
        }
    }
}
