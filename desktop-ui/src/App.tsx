import { useCallback, useEffect, useRef, useState } from "react";
import type { CSSProperties } from "react";
import { getCurrentWindow } from "@tauri-apps/api/window";
import { listen } from "@tauri-apps/api/event";
import type { KeyboardEvent as ReactKeyboardEvent } from "react";
import { ArrowRight, Check, Copy, Keyboard, Minus, Monitor, RefreshCw, Settings2, SlidersHorizontal, Square, Sun, X } from "lucide-react";
import type { LucideIcon } from "lucide-react";
import type { AppSettings, AppSnapshot, BackendEvent, DisplayInfo } from "./api";
import { request } from "./api";
import { BrightnessSliderWindow } from "./Overlay";

type Page = "displays" | "preferences";
type IconName = "sun" | "sliders" | "settings" | "refresh" | "monitor" | "check" | "arrow" | "minimize" | "maximize" | "restore" | "close";

const icons: Record<IconName, LucideIcon> = {
  sun: Sun,
  sliders: SlidersHorizontal,
  settings: Settings2,
  refresh: RefreshCw,
  monitor: Monitor,
  check: Check,
  arrow: ArrowRight,
  minimize: Minus,
  maximize: Square,
  restore: Copy,
  close: X,
};

function Icon({ name, size = 18 }: { name: IconName; size?: number }) {
  const IconComponent = icons[name];
  return <IconComponent size={size} strokeWidth={1.75} aria-hidden="true" focusable="false" />;
}

const defaultSettings: AppSettings = {
  stepPercent: 10,
  minPercent: 10,
  maxPercent: 100,
  debounceMs: 150,
  ignoreMonitors: [],
  checkForUpdates: true,
  hotkeyModifiers: 3,
};

export default function App() {
  const label = getCurrentWindow().label;
  if (label === "slider") return <BrightnessSliderWindow />;
  return <DesktopWindow />;
}

function formatHotkey(modifiers: number) {
  const parts: string[] = [];
  if (modifiers & 2) parts.push("Ctrl");
  if (modifiers & 1) parts.push("Alt");
  if (modifiers & 4) parts.push("Shift");
  if (modifiers & 8) parts.push("Win");
  return `${parts.join(" + ")} + ↑ / ↓`;
}

function DesktopWindow() {
  const currentWindow = useRef(getCurrentWindow()).current;
  const [page, setPage] = useState<Page>("displays");
  const [maximized, setMaximized] = useState(false);
  const [snapshot, setSnapshot] = useState<AppSnapshot | null>(null);
  const [draft, setDraft] = useState<AppSettings>(defaultSettings);
  const [startup, setStartup] = useState(false);
  const [dirty, setDirty] = useState(false);
  const [busy, setBusy] = useState(false);
  const [refreshing, setRefreshing] = useState(false);
  const [notice, setNotice] = useState("");
  const [error, setError] = useState("");
  const [recordingShortcut, setRecordingShortcut] = useState(false);
  const [shortcutError, setShortcutError] = useState("");
  const initialized = useRef(false);
  const sliderTimers = useRef(new Map<string, number>());
  const refreshingRef = useRef(false);

  useEffect(() => {
    let disposed = false;
    let unlisten: (() => void) | undefined;
    const syncMaximized = async () => {
      try {
        const value = await currentWindow.isMaximized();
        if (!disposed) setMaximized(value);
      } catch {
        // The title-bar control remains usable if window-state lookup is unavailable.
      }
    };
    void syncMaximized();
    void currentWindow.onResized(() => void syncMaximized()).then((stop) => {
      if (disposed) stop();
      else unlisten = stop;
    }).catch(() => undefined);
    return () => {
      disposed = true;
      unlisten?.();
    };
  }, [currentWindow]);

  const load = useCallback(async () => {
    try {
      const state = await request<AppSnapshot>("get_state");
      setSnapshot(state);
      setError("");
      if (!initialized.current || !dirty) {
        setDraft(state.settings);
        setStartup(state.launchAtSignIn);
        initialized.current = true;
      }
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : String(reason));
    }
  }, [dirty]);

  useEffect(() => {
    void load();
    const timer = window.setInterval(() => void load(), 1500);
    return () => {
      window.clearInterval(timer);
      sliderTimers.current.forEach(window.clearTimeout);
    };
  }, [load]);

  useEffect(() => {
    let disposed = false;
    let unlisten: (() => void) | undefined;
    void listen<BackendEvent>("glowdesk-event", ({ payload }) => {
      if (payload.kind === "state_changed") void load();
      if (payload.kind === "navigate_preferences") setPage("preferences");
      if (payload.kind === "notification") {
        setNotice(payload.message ?? "GlowDesk update status changed");
        window.setTimeout(() => setNotice(""), 3000);
      }
      if (payload.kind === "error") setError(payload.message ?? "GlowDesk could not complete that action");
    }).then((stop) => {
      if (disposed) stop();
      else unlisten = stop;
    }).catch((reason: unknown) => setError(reason instanceof Error ? reason.message : String(reason)));
    return () => {
      disposed = true;
      unlisten?.();
    };
  }, [load]);

  const refresh = async () => {
    if (refreshingRef.current) return;
    refreshingRef.current = true;
    setRefreshing(true);
    try {
      await request("refresh");
      setNotice("Display scan started");
      window.setTimeout(() => setNotice(""), 1800);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : String(reason));
    } finally {
      refreshingRef.current = false;
      setRefreshing(false);
    }
  };

  const changeBrightness = (display: DisplayInfo, percent: number) => {
    setSnapshot((current) => current && ({
      ...current,
      displays: current.displays.map((item) => item.id === display.id ? { ...item, percent, unknown: false } : item),
    }));
    const previous = sliderTimers.current.get(display.id);
    if (previous) window.clearTimeout(previous);
    const timer = window.setTimeout(() => {
      void request("set_brightness", { id: display.id, percent }).catch((reason: unknown) => {
        setError(reason instanceof Error ? reason.message : String(reason));
      });
      sliderTimers.current.delete(display.id);
    }, snapshot?.settings.debounceMs ?? 150);
    sliderTimers.current.set(display.id, timer);
  };

  const updateDraft = (next: AppSettings) => {
    setDraft(next);
    setDirty(true);
  };

  const recordShortcut = (event: ReactKeyboardEvent<HTMLButtonElement>) => {
    if (!recordingShortcut) return;
    event.preventDefault();
    event.stopPropagation();
    if (event.key === "Escape") {
      setRecordingShortcut(false);
      setShortcutError("");
      return;
    }
    if (event.key !== "ArrowUp" && event.key !== "ArrowDown") return;
    const modifiers = (event.altKey ? 1 : 0) | (event.ctrlKey ? 2 : 0) | (event.shiftKey ? 4 : 0) | (event.metaKey ? 8 : 0);
    if (modifiers === 0) {
      setShortcutError("Add at least one modifier key, then press ↑ or ↓.");
      return;
    }
    updateDraft({ ...draft, hotkeyModifiers: modifiers });
    setShortcutError("");
    setRecordingShortcut(false);
  };

  const save = async () => {
    setBusy(true);
    try {
      await request("save_settings", { settings: draft, launchAtSignIn: startup });
      setDirty(false);
      setNotice("Preferences saved");
      await load();
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : String(reason));
    } finally {
      setBusy(false);
      window.setTimeout(() => setNotice(""), 2400);
    }
  };

  const discard = () => {
    if (!snapshot) return;
    setDraft(snapshot.settings);
    setStartup(snapshot.launchAtSignIn);
    setDirty(false);
  };

  const displays = snapshot?.displays ?? [];
  const available = displays.filter((display) => !display.unknown && !display.offline);
  const average = available.length ? Math.round(available.reduce((total, display) => total + display.percent, 0) / available.length) : 0;
  const toggleMaximize = async () => {
    await currentWindow.toggleMaximize();
    setMaximized(await currentWindow.isMaximized());
  };

  return (
    <div className="app-shell">
      <header className="window-titlebar">
        <div className="titlebar-drag-region" onMouseDown={(event) => { if (event.button === 0) void currentWindow.startDragging(); }} onDoubleClick={() => void toggleMaximize()}>
          <span className="titlebar-mark"><Icon name="sun" size={16} /></span>
          <strong>{snapshot?.isDevelopment ? "GlowDesk Dev" : "GlowDesk"}</strong>
        </div>
        <div className="window-controls">
          <button className="window-control" aria-label="Minimize window" title="Minimize" onClick={() => void currentWindow.minimize()}><Icon name="minimize" size={15} /></button>
          <button className="window-control" aria-label={maximized ? "Restore window" : "Maximize window"} title={maximized ? "Restore" : "Maximize"} onClick={() => void toggleMaximize()}><Icon name={maximized ? "restore" : "maximize"} size={14} /></button>
          <button className="window-control close" aria-label="Hide GlowDesk" title="Hide GlowDesk" onClick={() => void currentWindow.hide()}><Icon name="close" size={15} /></button>
        </div>
      </header>

      <div className="workspace">
        <aside className="sidebar">
          <nav className="navigation" aria-label="Main navigation">
            <button className={`nav-item ${page === "displays" ? "selected" : ""}`} aria-current={page === "displays" ? "page" : undefined} onClick={() => setPage("displays")}><Icon name="monitor" /><span>Displays</span></button>
            <button className={`nav-item ${page === "preferences" ? "selected" : ""}`} aria-current={page === "preferences" ? "page" : undefined} onClick={() => setPage("preferences")}><Icon name="settings" /><span>Preferences</span></button>
          </nav>
          <div className="sidebar-bottom">
            <div className="version-block"><span>Version</span><strong>{snapshot?.version ?? "—"}{snapshot?.isDevelopment ? " · Dev" : ""}</strong></div>
          </div>
        </aside>

      <main className="main-area">
        {error && <div className="error-banner" role="alert"><span>{error}</span><button onClick={() => setError("")} aria-label="Dismiss">×</button></div>}
        {notice && <div className="notice" role="status"><Icon name="check" size={15} />{notice}</div>}

        {page === "displays" ? (
          <section className="page-content displays-page">
            <div className="page-heading">
              <div className="page-title-block"><h1>Displays</h1><p>Set brightness for each connected screen.</p></div>
              <div className="display-heading-actions">
                <button className={`icon-button ${refreshing ? "is-refreshing" : ""}`} onClick={() => void refresh()} aria-label="Refresh displays" aria-busy={refreshing} disabled={refreshing} title="Refresh displays"><Icon name="refresh" /></button>
              </div>
            </div>

            {displays.length ? (
              <>
                <div className="display-summary">
                  <span className="summary-label">Average brightness</span>
                  <strong className="summary-value">{available.length ? `${average}%` : "—"}</strong>
                  <span className="summary-sub">{available.length ? `${available.length} ${available.length === 1 ? "display" : "displays"}` : "No active displays"}</span>
                </div>
                <div className="display-grid">
                  {displays.map((display, index) => <DisplayCard key={display.id} display={display} index={index} onChange={(value) => changeBrightness(display, value)} />)}
                </div>
              </>
            ) : <div className="empty-state"><div className="empty-orbit"><Icon name="monitor" size={28} /></div><h2>Waiting for a display</h2><p>Connect an external monitor with DDC/CI enabled, then scan again.</p><button className="button primary" onClick={() => void refresh()}><Icon name="refresh" size={16} /> Scan displays</button></div>}

          </section>
        ) : (
          <section className="page-content preferences-page">
            <div className="page-heading preferences-heading"><div className="page-title-block"><h1>Preferences</h1><p>Configure shortcuts, startup, and monitor selection.</p></div><div className="preferences-actions"><button className="button quiet" onClick={discard} disabled={!dirty}>Discard</button><button className="button primary" onClick={() => void save()} disabled={!dirty || busy}>{busy ? "Saving…" : "Save changes"}</button></div></div>
            <div className="preferences-layout">
              <div className="preferences-column">
                <article className="settings-card shortcut-card">
                  <div className="card-heading"><div className="settings-icon"><Keyboard size={18} strokeWidth={1.75} aria-hidden="true" /></div><div><h2>Brightness shortcut</h2><p>Use the same modifier keys with either arrow.</p></div></div>
                  <div className="shortcut-setting">
                    <div><strong>Adjust brightness</strong><small>Up increases; down decreases.</small></div>
                    <button
                      className={`shortcut-recorder ${recordingShortcut ? "recording" : ""}`}
                      type="button"
                      aria-pressed={recordingShortcut}
                      onClick={() => { setShortcutError(""); setRecordingShortcut(true); }}
                      onKeyDown={recordShortcut}
                      onBlur={() => setRecordingShortcut(false)}
                    >
                      <Keyboard size={15} strokeWidth={1.8} aria-hidden="true" />
                      <span>{recordingShortcut ? "Press shortcut…" : formatHotkey(draft.hotkeyModifiers)}</span>
                    </button>
                  </div>
                  <small className={`shortcut-hint ${shortcutError ? "error" : ""}`} role={shortcutError ? "alert" : "status"}>
                    {shortcutError || (recordingShortcut ? "Hold modifiers and press ↑ or ↓. Escape cancels." : "Select the shortcut to record a new combination.")}
                  </small>
                </article>
                <article className="settings-card">
                  <div className="card-heading"><div className="settings-icon"><Icon name="sliders" /></div><div><h2>Brightness behavior</h2><p>Choose step size, limits, and slider delay.</p></div></div>
                  <div className="setting-row range-row"><div><label htmlFor="step-percent">Keyboard step</label><small>Brightness change per shortcut</small></div><div className="range-control"><input id="step-percent" type="range" min="1" max="25" value={draft.stepPercent} style={{ "--range-value": `${((draft.stepPercent - 1) / 24) * 100}%` } as CSSProperties} onChange={(event) => updateDraft({ ...draft, stepPercent: Number(event.target.value) })} /><strong>{draft.stepPercent}%</strong></div></div>
                  <div className="setting-row limits-row"><div><label>Brightness limits</label><small>Keep a comfortable minimum and maximum.</small></div><div className="number-pair"><label><span>Min</span><input aria-label="Minimum brightness" type="number" min="0" max={draft.maxPercent - 1} value={draft.minPercent} onChange={(event) => updateDraft({ ...draft, minPercent: Math.max(0, Math.min(Number(event.target.value) || 0, draft.maxPercent - 1)) })} /></label><b>—</b><label><span>Max</span><input aria-label="Maximum brightness" type="number" min={draft.minPercent + 1} max="100" value={draft.maxPercent} onChange={(event) => updateDraft({ ...draft, maxPercent: Math.min(100, Math.max(Number(event.target.value) || 100, draft.minPercent + 1)) })} /></label></div></div>
                  <div className="setting-row"><div><label htmlFor="debounce">Slider response</label><small>Delay before applying slider movement</small></div><div className="inline-number"><input id="debounce" type="number" min="1" max="10000" step="25" value={draft.debounceMs} onChange={(event) => updateDraft({ ...draft, debounceMs: Math.min(10000, Math.max(1, Number(event.target.value) || 1)) })} /><span>ms</span></div></div>
                </article>
                <article className="settings-card startup-card">
                  <div className="card-heading"><div className="settings-icon"><Icon name="settings" /></div><div><h2>Startup and updates</h2><p>Manage sign-in and release checks.</p></div></div>
                  <ToggleRow title="Launch at sign-in" detail="Keep display controls ready when you log in." checked={startup} onChange={(checked) => { setStartup(checked); setDirty(true); }} />
                  <ToggleRow title="Check for updates on startup" detail={snapshot?.isDevelopment ? "Updates are disabled in development builds." : "GlowDesk checks quietly when it starts."} checked={draft.checkForUpdates} disabled={snapshot?.isDevelopment} onChange={(checked) => updateDraft({ ...draft, checkForUpdates: checked })} />
                </article>
              </div>
              <div className="preferences-column">
                <article className="settings-card ignored-card">
                  <div className="card-heading"><div className="settings-icon"><Icon name="monitor" /></div><div><h2>Included displays</h2><p>Choose which screens respond to shortcuts.</p></div></div>
                  {displays.length ? <div className="display-choice-list">{displays.map((display) => <label className="display-choice" key={display.id}><input type="checkbox" checked={!draft.ignoreMonitors.includes(display.id)} onChange={(event) => {
                    const ignored = new Set(draft.ignoreMonitors);
                    if (event.target.checked) ignored.delete(display.id); else ignored.add(display.id);
                    updateDraft({ ...draft, ignoreMonitors: Array.from(ignored) });
                  }} /><span className="choice-monitor"><Icon name="monitor" size={16} /></span><span className="choice-name"><strong>{display.description}</strong><small>{display.id}</small></span><span className="choice-percent">{display.unknown ? "—" : `${display.percent}%`}</span></label>)}</div> : <div className="no-displays">No external displays are currently detected.</div>}
                </article>
              </div>
            </div>
            <div className="preferences-footer"><span>Settings stay on this PC</span></div>
          </section>
        )}
      </main>
      </div>
    </div>
  );
}

function DisplayCard({ display, index, onChange }: { display: DisplayInfo; index: number; onChange: (value: number) => void }) {
  const status = display.offline ? "Not responding" : display.unknown ? "Reading monitor" : "";
  const value = display.percent;
  return (
    <article className={`display-card ${display.unknown || display.offline ? "unavailable" : ""}`} style={{ animationDelay: `${index * 70}ms` }}>
      <div className="display-card-top"><div className="display-icon"><Icon name="monitor" size={20} /></div>{status && <div className="display-status muted-status"><i />{status}</div>}</div>
      <div className="display-name"><span>Screen {index + 1}</span><h2>{display.description}</h2></div>
      <div className="brightness-value"><strong>{display.unknown ? "—" : value}<span>{display.unknown ? "" : "%"}</span></strong><span>Current level</span></div>
      <div className="slider-wrap"><input aria-label={`Brightness for ${display.description}`} type="range" min="0" max="100" value={value} disabled={display.unknown || display.offline} style={{ "--range-value": `${value}%` } as CSSProperties} onChange={(event) => onChange(Number(event.target.value))} /><div className="slider-scale"><span>0%</span><span>100%</span></div></div>
      <div className="card-bottom"><button onClick={() => onChange(Math.min(value + 10, 100))} disabled={display.unknown || display.offline}>+10% <Icon name="arrow" size={13} /></button></div>
    </article>
  );
}

function ToggleRow({ title, detail, checked, disabled, onChange }: { title: string; detail: string; checked: boolean; disabled?: boolean; onChange: (checked: boolean) => void }) {
  return <div className={`setting-row toggle-setting ${disabled ? "disabled" : ""}`}><div><label>{title}</label><small>{detail}</small></div><button className={`toggle ${checked ? "on" : ""}`} role="switch" aria-label={title} aria-checked={checked} disabled={disabled} onClick={() => onChange(!checked)}><span /></button></div>;
}