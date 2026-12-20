// Downloads a file streamed from .NET via DotNetStreamReference
window.downloadFileFromStream = async (fileName, contentType, contentStreamReference) => {
    const arrayBuffer = await contentStreamReference.arrayBuffer();
    const blob = new Blob([arrayBuffer], { type: contentType });
    const url = URL.createObjectURL(blob);

    const anchorElement = document.createElement("a");
    anchorElement.href = url;
    anchorElement.download = fileName ?? "";
    anchorElement.click();
    anchorElement.remove();

    URL.revokeObjectURL(url);
};

// Language of the scorer page: the saved choice, otherwise the first language of the device that is supported.
window.pqmLanguage = {
    get: function (supported) {
        try {
            const saved = localStorage.getItem("pqm-language");
            if (saved && supported.includes(saved)) {
                return saved;
            }
        } catch (e) {
            // Storage can be blocked, the device language decides then
        }

        const candidates = navigator.languages && navigator.languages.length
            ? navigator.languages
            : [navigator.language];

        for (const candidate of candidates) {
            const code = (candidate || "").toLowerCase().split("-")[0];
            if (supported.includes(code)) {
                return code;
            }
        }

        return supported[0];
    },

    set: function (code) {
        try {
            localStorage.setItem("pqm-language", code);
        } catch (e) {
            // The choice then only lasts until the page is closed
        }
    }
};

// Ctrl+K (Cmd+K on macOS) jumps to the global search box.
document.addEventListener("keydown", function (e) {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
        const search = document.getElementById("global-search");
        if (search) {
            e.preventDefault();
            search.focus();
            search.select();
        }
    }
});
