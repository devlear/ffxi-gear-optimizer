// The loading galka (centre of the page while game data loads) shrinks into its place beside the sidebar title.
// The loader itself is gone by the time this runs, so the flight starts from where it stood: the centre of <main>,
// sized as .boot-galka is in app.css.
const GALKA_ASPECT = 500 / 710;

function loaderRect() {
    const main = document.querySelector("main");
    if (!main) return null;
    const area = main.getBoundingClientRect();
    const height = Math.min(window.innerHeight * 0.6, 416);
    const width = height * GALKA_ASPECT;
    // The loader's <main> runs from below the sidebar (on narrow screens it sits on top) to the bottom of the window.
    const top = Math.max(area.top, 0);
    return {
        left: area.left + (area.width - width) / 2,
        top: top + (window.innerHeight - top - height) / 2,
        width,
        height,
    };
}

export function flyToTitle(selector) {
    const target = document.querySelector(selector);
    if (!target || window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    const from = loaderRect();
    const to = target.getBoundingClientRect();
    if (!from || to.width === 0) return;

    const flyer = target.cloneNode(true);
    flyer.removeAttribute("id");
    Object.assign(flyer.style, {
        position: "fixed", left: `${to.left}px`, top: `${to.top}px`, width: `${to.width}px`, height: `${to.height}px`,
        margin: "0", zIndex: "2000", pointerEvents: "none", transformOrigin: "top left",
    });
    target.style.visibility = "hidden";
    document.body.appendChild(flyer);

    const scale = from.height / to.height;
    const animation = flyer.animate(
        [
            { transform: `translate(${from.left - to.left}px, ${from.top - to.top}px) scale(${scale})` },
            { transform: "translate(0, 0) scale(1)" },
        ],
        { duration: 800, easing: "cubic-bezier(0.5, 0, 0.2, 1)", fill: "forwards" });
    const land = () => {
        target.style.visibility = "";
        flyer.remove();
    };
    animation.onfinish = land;
    animation.oncancel = land;
}
