#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

use serde::Deserialize;
use serde_json::Value;
use std::fs::OpenOptions;
use std::io::{BufRead, BufReader, Write};
use std::thread;
use std::time::Duration;
use tauri::menu::{Menu, MenuItem, PredefinedMenuItem};
use tauri::tray::{MouseButton, MouseButtonState, TrayIconBuilder, TrayIconEvent};
use tauri::{Emitter, LogicalSize, Manager, PhysicalPosition, Position, Size, State};

struct BackendBridge {
    pipe_name: String,
}

#[derive(Deserialize)]
struct BackendResponse {
    ok: bool,
    result: Option<Value>,
    error: Option<String>,
}

#[tauri::command]
fn backend_request(
    state: State<'_, BackendBridge>,
    command: String,
    payload: Option<Value>,
) -> Result<Value, String> {
    backend_request_for_pipe(&state.pipe_name, &command, payload)
}

#[tauri::command]
fn resize_slider_window(app: tauri::AppHandle, height: f64) -> Result<(), String> {
    if !height.is_finite() || !(160.0..=400.0).contains(&height) {
        return Err("The brightness popup height is outside the allowed range.".to_string());
    }
    let window = app
        .get_webview_window("slider")
        .ok_or_else(|| "The brightness popup is unavailable.".to_string())?;
    let position = window.outer_position().map_err(|error| error.to_string())?;
    let size = window.outer_size().map_err(|error| error.to_string())?;
    let scale = window.scale_factor().map_err(|error| error.to_string())?;
    let offset = size.height as i32 - (height * scale).round() as i32;
    window
        .set_size(Size::Logical(LogicalSize::new(420.0, height)))
        .map_err(|error| error.to_string())?;
    window
        .set_position(Position::Physical(PhysicalPosition::new(
            position.x,
            position.y.saturating_add(offset),
        )))
        .map_err(|error| error.to_string())
}

fn backend_request_for_pipe(pipe_name: &str, command: &str, payload: Option<Value>) -> Result<Value, String> {
    let pipe_path = format!(r"\\.\pipe\{}", pipe_name);
    let mut pipe = OpenOptions::new()
        .read(true)
        .write(true)
        .open(&pipe_path)
        .map_err(|error| format!("GlowDesk background service is unavailable: {error}"))?;

    let request = serde_json::json!({ "command": command, "payload": payload });
    serde_json::to_writer(&mut pipe, &request).map_err(|error| error.to_string())?;
    pipe.write_all(b"\n").map_err(|error| error.to_string())?;
    pipe.flush().map_err(|error| error.to_string())?;

    let mut response_line = String::new();
    BufReader::new(pipe)
        .read_line(&mut response_line)
        .map_err(|error| error.to_string())?;
    let response: BackendResponse =
        serde_json::from_str(&response_line).map_err(|error| error.to_string())?;
    if !response.ok {
        return Err(response
            .error
            .unwrap_or_else(|| "GlowDesk could not complete that request.".to_string()));
    }

    Ok(response.result.unwrap_or(Value::Null))
}

fn show_window(app: &tauri::AppHandle, label: &str) {
    if let Some(window) = app.get_webview_window(label) {
        let _ = window.unminimize();
        let _ = window.show();
        let _ = window.set_focus();
    }
}

fn show_slider(app: &tauri::AppHandle, tray_position: Option<PhysicalPosition<f64>>) {
    if let Some(window) = app.get_webview_window("slider") {
        let monitors = window.available_monitors().unwrap_or_default();
        let monitor = tray_position
            .and_then(|position| {
                monitors.into_iter().find(|monitor| {
                    let origin = monitor.position();
                    let size = monitor.size();
                    position.x >= origin.x as f64
                        && position.x < (origin.x + size.width as i32) as f64
                        && position.y >= origin.y as f64
                        && position.y < (origin.y + size.height as i32) as f64
                })
            })
            .or_else(|| window.primary_monitor().ok().flatten());

        if let Some(monitor) = monitor {
            let work_area = monitor.work_area();
            let scale = monitor.scale_factor();
            let width = (420.0 * scale).round() as i32;
            let height = (160.0 * scale).round() as i32;
            let margin = (12.0 * scale).round() as i32;
            let x = (work_area.position.x + work_area.size.width as i32 - width - margin)
                .max(work_area.position.x);
            let y = (work_area.position.y + work_area.size.height as i32 - height - margin)
                .max(work_area.position.y);

            let _ = window.set_size(Size::Logical(LogicalSize::new(420.0, 160.0)));
            let _ = window.set_position(Position::Physical(PhysicalPosition::new(x, y)));
        }

        let _ = window.unminimize();
        let _ = window.show();
        let _ = window.set_focus();
    }
}

fn report_error(app: &tauri::AppHandle, message: impl Into<String>) {
    show_window(app, "main");
    let _ = app.emit("glowdesk-event", serde_json::json!({ "kind": "error", "message": message.into() }));
}

fn main() {
    let pipe_name = std::env::var("GLOWDESK_BRIDGE_PIPE")
        .expect("GlowDesk must start the desktop window with its private backend pipe.");

    tauri::Builder::default()
        .manage(BackendBridge { pipe_name: pipe_name.clone() })
        .invoke_handler(tauri::generate_handler![backend_request, resize_slider_window])
        .setup(move |app| {
            #[cfg(target_os = "windows")]
            if let Some(slider_window) = app.get_webview_window("slider") {
                if let Err(error) = window_vibrancy::clear_acrylic(&slider_window) {
                    eprintln!("Could not clear acrylic backdrop: {error}");
                }
            }

            let window = app
                .get_webview_window("main")
                .expect("GlowDesk's main window must be configured.");
            if cfg!(debug_assertions) {
                window.set_title("GlowDesk Dev").expect("could not set development window title");
            }

            let open = MenuItem::with_id(app, "open", "Open GlowDesk", true, None::<&str>)?;
            let brightness = MenuItem::with_id(app, "brightness", "Brightness slider", true, None::<&str>)?;
            let refresh = MenuItem::with_id(app, "refresh", "Refresh displays", true, None::<&str>)?;
            let preferences = MenuItem::with_id(app, "preferences", "Preferences", true, None::<&str>)?;
            let logs = MenuItem::with_id(app, "logs", "Open log folder", true, None::<&str>)?;
            let check_updates = MenuItem::with_id(
                app,
                "check_updates",
                "Check for updates",
                !cfg!(debug_assertions),
                None::<&str>,
            )?;
            let restart = MenuItem::with_id(
                app,
                "restart_update",
                "Restart to update",
                !cfg!(debug_assertions),
                None::<&str>,
            )?;
            let separator = PredefinedMenuItem::separator(app)?;
            let quit_label = if cfg!(debug_assertions) { "Quit GlowDesk Dev" } else { "Quit GlowDesk" };
            let quit = MenuItem::with_id(app, "quit", quit_label, true, None::<&str>)?;
            let menu = Menu::with_items(
                app,
                &[&open, &brightness, &refresh, &separator, &preferences, &logs, &check_updates, &restart, &quit],
            )?;
            let icon = tauri::image::Image::from_bytes(include_bytes!("../../../src/GlowDesk/Assets/icon.ico"))?;
            let tray_pipe = pipe_name.clone();
            TrayIconBuilder::new()
                .icon(icon)
                .tooltip(if cfg!(debug_assertions) { "GlowDesk Dev" } else { "GlowDesk" })
                .menu(&menu)
                .show_menu_on_left_click(false)
                .on_menu_event(move |app, event| {
                    let command = match event.id().as_ref() {
                        "open" => {
                            show_window(app, "main");
                            return;
                        }
                        "brightness" => {
                            show_slider(app, None);
                            return;
                        }
                        "refresh" => "refresh",
                        "preferences" => {
                            show_window(app, "main");
                            let _ = app.emit("glowdesk-event", serde_json::json!({ "kind": "navigate_preferences" }));
                            return;
                        }
                        "logs" => "open_log_folder",
                        "check_updates" => {
                            show_window(app, "main");
                            "check_updates"
                        }
                        "restart_update" => "restart_update",
                        "quit" => "quit",
                        _ => return,
                    };
                    match backend_request_for_pipe(&tray_pipe, command, None) {
                        Ok(_) if command == "quit" || command == "restart_update" => app.exit(0),
                        Ok(_) => {},
                        Err(error) => report_error(app, error),
                    }
                })
                .on_tray_icon_event(|tray, event| {
                    if let TrayIconEvent::Click {
                        position,
                        button: MouseButton::Left,
                        button_state: MouseButtonState::Up,
                        ..
                    } = event
                    {
                        show_slider(tray.app_handle(), Some(position));
                    }
                })
                .build(app)?;

            if std::env::var("GLOWDESK_OPEN_MAIN").as_deref() == Ok("1") {
                show_window(app.handle(), "main");
            }

            let event_pipe = pipe_name.clone();
            let handle = app.handle().clone();
            thread::spawn(move || loop {
                if let Ok(Value::Array(events)) = backend_request_for_pipe(&event_pipe, "take_events", None) {
                    for event in events {
                        if event.get("kind").and_then(Value::as_str) == Some("brightness_gesture") {
                            show_slider(&handle, None);
                        }
                        if matches!(event.get("kind").and_then(Value::as_str), Some("notification" | "error")) {
                            show_window(&handle, "main");
                        }
                        let _ = handle.emit("glowdesk-event", event);
                    }
                }
                thread::sleep(Duration::from_millis(160));
            });

            Ok(())
        })
        .on_window_event(|window, event| {
            if let tauri::WindowEvent::CloseRequested { api, .. } = event {
                api.prevent_close();
                let _ = window.hide();
            }
        })
        .run(tauri::generate_context!())
        .expect("error while running GlowDesk desktop window");
}