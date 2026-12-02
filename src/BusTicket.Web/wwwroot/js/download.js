// Saves bytes the app already holds (e.g. a ticket PDF fetched with the access token) as a file.
// A blob: URL and a temporary <a download> need no inline script, so the strict CSP in index.html stays as it is.

export function saveFile(fileName, contentType, bytes) {
    const blob = new Blob([bytes], { type: contentType });
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement("a");
    anchor.href = url;
    anchor.download = fileName;
    anchor.rel = "noopener";
    anchor.hidden = true;
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    // Some browsers read the blob after click() returns; release it a little later.
    setTimeout(() => URL.revokeObjectURL(url), 30000);
}
