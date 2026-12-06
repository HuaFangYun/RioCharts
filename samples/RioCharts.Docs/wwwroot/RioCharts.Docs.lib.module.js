// Blazor JS initializer: runs once Blazor WebAssembly has started and rendered the app.
// Hides the top progress bar shown over prerendered pages (index.html, .boot-progress).
export function afterWebAssemblyStarted() {
    document.documentElement.classList.add("app-started");
    setTimeout(() => document.querySelector(".boot-progress")?.remove(), 400);

    // Ctrl+K (Cmd+K) or "/" outside a text field opens search: a click on the header's search button.
    document.addEventListener("keydown", e => {
        const field = e.target.closest?.("input, textarea, select, [contenteditable]");
        if ((e.key === "k" && (e.ctrlKey || e.metaKey)) || (e.key === "/" && !field && !e.ctrlKey && !e.metaKey && !e.altKey)) {
            const button = document.querySelector(".search-button");
            if (!button) return;
            e.preventDefault();
            button.click();
        }
    });

    // "On this page": marks the last section whose top has scrolled past the header.
    let pending = false;
    const mark = () => {
        pending = false;
        const links = document.querySelectorAll(".toc a");
        let current = null;
        for (const link of links) {
            const target = document.getElementById(link.hash.slice(1));
            if (target && target.getBoundingClientRect().top < 120) current = link;
        }
        for (const link of links) {
            if (link === current) link.setAttribute("aria-current", "location");
            else link.removeAttribute("aria-current");
        }
    };
    const schedule = () => { if (!pending) { pending = true; requestAnimationFrame(mark); } };
    addEventListener("scroll", schedule, { passive: true });
    // Page changes inside the app: the list is new, so mark it once it is drawn.
    new MutationObserver(schedule).observe(document.body, { childList: true, subtree: true });
    schedule();
}
