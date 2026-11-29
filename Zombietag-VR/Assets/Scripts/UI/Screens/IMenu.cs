// What a screen can ask of the menu around it.
namespace ZombieTag.UI
{
    public interface IMenu
    {
        /** Builds the current page again, keeping the selection. */
        void Redraw();

        /** A short message at the top of the screen; `emoji` is drawn as its icon. */
        void Toast(string english, bool good, string emoji = null);

        void Open(Page page);

        /** Someone signed in: their profile is fetched and the home screen opens. */
        void SignedIn();

        void SignOut();

        void OpenShop(string tab);

        /** The map choice, the step of the play flow after the skin. */
        void ChooseMap();

        /** The VR-only editor of the 3D character. */
        void EditCharacter();
    }
}
