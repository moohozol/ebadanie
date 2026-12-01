window.mindColorsReport = {
    takeCode: function () {
        const prefix = "#report=";
        if (!window.location.hash.startsWith(prefix)) return null;
        const code = window.location.hash.substring(prefix.length);
        history.replaceState(history.state, "", window.location.pathname + window.location.search);
        return code;
    }
};
