import { invoke } from "@tauri-apps/api/core";

export interface AppSettings {
  stepPercent: number;
  minPercent: number;
  maxPercent: number;
  debounceMs: number;
  ignoreMonitors: string[];
  checkForUpdates: boolean;
  hotkeyModifiers: number;
}

export interface DisplayInfo {
  id: string;
  description: string;
  percent: number;
  max: number;
  unknown: boolean;
  offline: boolean;
}

export interface AppSnapshot {
  settings: AppSettings;
  displays: DisplayInfo[];
  launchAtSignIn: boolean;
  version: string;
  isDevelopment: boolean;
  updatePending: boolean;
}

export interface BackendEvent {
  kind: "state_changed" | "brightness_gesture" | "notification" | "error" | "navigate_preferences";
  message?: string;
  displays?: DisplayInfo[];
}

export async function request<T>(command: string, payload?: unknown): Promise<T> {
  return invoke<T>("backend_request", { command, payload });
}

export async function resizeSliderWindow(height: number): Promise<void> {
  await invoke("resize_slider_window", { height });
}