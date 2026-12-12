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
