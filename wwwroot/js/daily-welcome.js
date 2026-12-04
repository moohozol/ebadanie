const invitationEntry = window.location.pathname.replace(/\/+$/, "").toLowerCase() === "/mindcolors/invitation" &&
    window.location.hash.startsWith("#invitation=") &&
    window.location.hash.length > "#invitation=".length;

window.ebadanieDailyWelcome = {
    shouldShow: function (isDevelopment) {
        if (invitationEntry) {
            return false;
        }

        const key = "ebadanie.daily-welcome.last-shown";

        if (isDevelopment) {
            const sessionKey = "ebadanie.daily-welcome.development-session-shown";

            if (window.sessionStorage.getItem(sessionKey) === "true") {
                return false;
            }

            window.sessionStorage.setItem(sessionKey, "true");
            return true;
        }

        const now = new Date();
        const today = [
            now.getFullYear(),
            String(now.getMonth() + 1).padStart(2, "0"),
            String(now.getDate()).padStart(2, "0")
        ].join("-");

        if (window.localStorage.getItem(key) === today) {
            return false;
        }

        window.localStorage.setItem(key, today);
        return true;
    }
};
