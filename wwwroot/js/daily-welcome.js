window.ebadanieDailyWelcome = {
    shouldShowToday: function () {
        const now = new Date();
        const today = [
            now.getFullYear(),
            String(now.getMonth() + 1).padStart(2, "0"),
            String(now.getDate()).padStart(2, "0")
        ].join("-");
        const key = "ebadanie.daily-welcome.last-shown";

        if (window.localStorage.getItem(key) === today) {
            return false;
        }

        window.localStorage.setItem(key, today);
        return true;
    }
};
