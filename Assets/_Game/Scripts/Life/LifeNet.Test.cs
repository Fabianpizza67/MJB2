#if UNITY_EDITOR || DEVELOPMENT_BUILD
namespace CityGame.Life
{
    /// <summary>Development builds only: a client that does not wait for answers, like somebody with a changed game.</summary>
    public sealed partial class LifeNet
    {
        /// <summary>Sends the same choice on the same page many times at once.</summary>
        public void TestRush(bool phone, MenuPage page, string act, string typed, int times)
        {
            for (int i = 0; i < times; i++)
            {
                PageRpc(phone, page.serial, page.key, act, typed ?? string.Empty);
            }
        }
    }
}
#endif
