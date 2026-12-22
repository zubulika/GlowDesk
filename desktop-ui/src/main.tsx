import React from "react";
import { createRoot } from "react-dom/client";
import { getCurrentWindow } from "@tauri-apps/api/window";
import App from "./App";
import "./studio.css";

const windowLabel = getCurrentWindow().label;
document.documentElement.dataset.window = windowLabel;
document.body.dataset.window = windowLabel;

createRoot(document.getElementById("root")!).render(
  <React.StrictMode>
    <App />
  </React.StrictMode>,
);