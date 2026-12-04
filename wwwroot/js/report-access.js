window.mindColorsReport = {
    takeInvitation: function () {
        const prefix = "#invitation=";
        if (!window.location.hash.startsWith(prefix)) return null;
        const code = window.location.hash.substring(prefix.length);
        history.replaceState(history.state, "", window.location.pathname + window.location.search);
        return code;
    },
    takeCode: function () {
        const prefix = "#report=";
        if (!window.location.hash.startsWith(prefix)) return null;
        const code = window.location.hash.substring(prefix.length);
        history.replaceState(history.state, "", window.location.pathname + window.location.search);
        return code;
    },
    copyLink: async function (button) {
        const success = document.getElementById("report-copy-success");
        const error = document.getElementById("report-copy-error");
        success.hidden = true;
        error.hidden = true;
        try {
            if (!navigator.clipboard || !button.dataset.reportUrl) {
                throw new Error("Clipboard unavailable");
            }
            await navigator.clipboard.writeText(button.dataset.reportUrl);
            success.hidden = false;
        } catch {
            error.hidden = false;
        }
    },
    downloadFileFromStream: async function (fileName, streamReference) {
        const bytes = await streamReference.arrayBuffer();
        const file = new Blob([bytes], { type: "application/pdf" });
        const url = URL.createObjectURL(file);
        const link = document.createElement("a");
        link.href = url;
        link.download = fileName;
        document.body.appendChild(link);
        link.click();
        link.remove();
        window.setTimeout(() => URL.revokeObjectURL(url), 1000);
    }
};
