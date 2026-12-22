import { useCallback, useEffect, useRef, useState } from "react";
import type { CSSProperties, RefObject } from "react";
import { listen } from "@tauri-apps/api/event";
import { getCurrentWindow } from "@tauri-apps/api/window";
import { ChevronDown, RefreshCw, Sun } from "lucide-react";
import type { AppSnapshot, BackendEvent, DisplayInfo } from "./api";
import { request, resizeSliderWindow } from "./api";

export function BrightnessSliderWindow() {
  const [snapshot, setSnapshot] = useState<AppSnapshot | null>(null);
  const [error, setError] = useState("");
  const [refreshing, setRefreshing] = useState(false);
  const [selectedDisplayId, setSelectedDisplayId] = useState<string | null>(null);
  const [monitorMenuOpen, setMonitorMenuOpen] = useState(false);
  const monitorTrigger = useRef<HTMLButtonElement>(null);
  const timers = useRef(new Map<string, number>());
  const currentWindow = useRef(getCurrentWindow()).current;

  const load = useCallback(async () => {
    try {
      setSnapshot(await request<AppSnapshot>("get_state"));
      setError("");
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : String(reason));
    }
  }, []);

  useEffect(() => {
    void load();
    const timer = window.setInterval(() => void load(), 2000);
    let disposed = false;
    let unlisten: (() => void) | undefined;
    void listen<BackendEvent>("glowdesk-event", ({ payload }) => {
      if (payload.kind === "state_changed") void load();
      if (payload.kind === "error") setError(payload.message ?? "GlowDesk could not complete that action");
    }).then((stop) => {
      if (disposed) stop();
      else unlisten = stop;
    }).catch((reason: unknown) => setError(reason instanceof Error ? reason.message : String(reason)));
    const hideOnBlur = () => window.setTimeout(() => {
      if (!document.hasFocus()) void currentWindow.hide();
    }, 120);
    window.addEventListener("blur", hideOnBlur);
    return () => {
      disposed = true;
      unlisten?.();
      window.clearInterval(timer);
      window.removeEventListener("blur", hideOnBlur);
      timers.current.forEach(window.clearTimeout);
    };
  }, [currentWindow, load]);

  const changeBrightness = (display: DisplayInfo, percent: number) => {
    setSnapshot((current) => current && ({
      ...current,
      displays: current.displays.map((item) => item.id === display.id ? { ...item, percent, unknown: false } : item),
    }));
    const previous = timers.current.get(display.id);
    if (previous) window.clearTimeout(previous);
    const timer = window.setTimeout(() => {
      void request("set_brightness", { id: display.id, percent }).catch((reason: unknown) => {
        setError(reason instanceof Error ? reason.message : String(reason));
      });
      timers.current.delete(display.id);
    }, snapshot?.settings.debounceMs ?? 150);
    timers.current.set(display.id, timer);
  };

  const refresh = async () => {
    setRefreshing(true);
    try {
      await request("refresh");
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : String(reason));
    } finally {
      setRefreshing(false);
    }
  };

  const displays = snapshot?.displays ?? [];
  const selectedDisplay = displays.find((display) => display.id === selectedDisplayId) ?? displays[0];

  useEffect(() => {
    if (selectedDisplayId && displays.some((display) => display.id === selectedDisplayId)) return;
    setSelectedDisplayId(displays[0]?.id ?? null);
  }, [displays, selectedDisplayId]);

  useEffect(() => {
    if (displays.length < 2 && monitorMenuOpen) setMonitorMenuOpen(false);
    const height = monitorMenuOpen && displays.length > 1
      ? 160 + Math.min(displays.length, 5) * 36 + 12
      : 160;
    void resizeSliderWindow(height).catch((reason: unknown) => {
      setError(reason instanceof Error ? reason.message : String(reason));
    });
  }, [displays.length, monitorMenuOpen]);

  return (
    <main className="brightness-panel">
      <header className="overlay-header">
        <div className="overlay-title"><strong>Brightness</strong></div>
      </header>

      {error && <div className="overlay-error" role="alert">{error}</div>}
      {selectedDisplay ? (
        <section
          className="overlay-display-list"
          aria-label="Display brightness control"
          onKeyDown={(event) => {
            if (event.key === "Escape" && monitorMenuOpen) {
              event.preventDefault();
              setMonitorMenuOpen(false);
              monitorTrigger.current?.focus();
            }
          }}
        >
          <BrightnessRow
            display={selectedDisplay}
            displays={displays}
            menuOpen={monitorMenuOpen}
            triggerRef={monitorTrigger}
            onToggleMenu={() => setMonitorMenuOpen((open) => !open)}
            onSelectDisplay={(id) => {
              setSelectedDisplayId(id);
              setMonitorMenuOpen(false);
              monitorTrigger.current?.focus();
            }}
            onChange={(value) => changeBrightness(selectedDisplay, value)}
          />
        </section>
      ) : (
        <div className="overlay-empty">
          <p>No displays detected</p>
          <button className="overlay-text-button" onClick={() => void refresh()} disabled={refreshing}><RefreshCw size={14} strokeWidth={1.75} />{refreshing ? "Scanning…" : "Scan displays"}</button>
        </div>
      )}
    </main>
  );
}

function BrightnessRow({
  display,
  displays,
  menuOpen,
  triggerRef,
  onToggleMenu,
  onSelectDisplay,
  onChange,
}: {
  display: DisplayInfo;
  displays: DisplayInfo[];
  menuOpen: boolean;
  triggerRef: RefObject<HTMLButtonElement | null>;
  onToggleMenu: () => void;
  onSelectDisplay: (id: string) => void;
  onChange: (value: number) => void;
}) {
  const unavailable = display.unknown || display.offline;
  const [rotation, setRotation] = useState(0);
  const previousPercent = useRef(display.percent);

  useEffect(() => {
    previousPercent.current = display.percent;
  }, [display.percent]);

  const handleChange = (percent: number) => {
    const change = percent - previousPercent.current;
    previousPercent.current = percent;
    if (change !== 0) setRotation((angle) => angle + change * 3.6);
    onChange(percent);
  };

  return (
    <article className={`overlay-display ${unavailable ? "unavailable" : ""}`}>
      <div className="overlay-display-meta">
        <div className="overlay-display-name">
          {displays.length > 1 ? (
            <button
              ref={triggerRef}
              className="overlay-monitor-trigger"
              type="button"
              aria-label={`Choose monitor. Current monitor: ${display.description}`}
              aria-haspopup="menu"
              aria-expanded={menuOpen}
              onClick={onToggleMenu}
            >
              <strong>{display.description}</strong>
              <ChevronDown size={16} strokeWidth={1.8} aria-hidden="true" />
            </button>
          ) : <strong>{display.description}</strong>}
          {unavailable && <span>{display.offline ? "Not responding" : "Reading monitor"}</span>}
        </div>
        <strong className="overlay-percent">{unavailable ? "—" : `${display.percent}%`}</strong>
      </div>
      {menuOpen && displays.length > 1 && (
        <div className="overlay-monitor-menu" role="menu" aria-label="Choose monitor">
          {displays.map((item) => (
            <button
              key={item.id}
              type="button"
              role="menuitemradio"
              aria-checked={item.id === display.id}
              className={item.id === display.id ? "selected" : ""}
              onClick={() => onSelectDisplay(item.id)}
            >
              <span>{item.description}</span>
              <strong>{item.unknown || item.offline ? "—" : `${item.percent}%`}</strong>
            </button>
          ))}
        </div>
      )}
      <div className="overlay-slider">
        <Sun className="overlay-slider-icon" size={19} strokeWidth={1.7} style={{ "--sun-angle": `${rotation}deg` } as CSSProperties} aria-hidden="true" />
        <input
          aria-label={`Brightness for ${display.description}`}
          type="range"
          min="0"
          max="100"
          value={display.percent}
          disabled={unavailable}
          style={{ "--range-value": `${display.percent}%` } as CSSProperties}
          onChange={(event) => handleChange(Number(event.target.value))}
        />
      </div>
    </article>
  );
}
