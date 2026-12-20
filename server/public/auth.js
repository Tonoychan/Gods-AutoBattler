"use strict";

async function authFetch(method, url, body) {
  const res = await fetch(url, {
    method,
    credentials: "include",
    headers: body ? { "Content-Type": "application/json" } : undefined,
    body: body ? JSON.stringify(body) : undefined,
  });
  const data = await res.json().catch(() => ({}));
  if (!res.ok) {
    throw new Error(data.error || `HTTP ${res.status}`);
  }
  return data;
}

function showAuthError(el, message) {
  if (!el) return;
  el.textContent = message || "";
  el.hidden = !message;
}

async function bindLoginForm() {
  const form = document.getElementById("login-form");
  if (!form) return;
  const errEl = document.getElementById("auth-error");
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    showAuthError(errEl, "");
    const email = /** @type {HTMLInputElement} */ (document.getElementById("login-email")).value;
    const password = /** @type {HTMLInputElement} */ (document.getElementById("login-password")).value;
    try {
      await authFetch("POST", "/auth/login", { email, password });
      window.location.href = "/";
    } catch (err) {
      showAuthError(errEl, err.message || "Login failed");
    }
  });
}

async function bindRegisterForm() {
  const form = document.getElementById("register-form");
  if (!form) return;
  const errEl = document.getElementById("auth-error");
  const okEl = document.getElementById("auth-success");
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    showAuthError(errEl, "");
    if (okEl) okEl.hidden = true;
    const email = /** @type {HTMLInputElement} */ (document.getElementById("register-email")).value;
    const displayName = /** @type {HTMLInputElement} */ (document.getElementById("register-name")).value;
    const password = /** @type {HTMLInputElement} */ (document.getElementById("register-password")).value;
    const password2 = /** @type {HTMLInputElement} */ (document.getElementById("register-password2")).value;
    if (password !== password2) {
      showAuthError(errEl, "Passwords do not match");
      return;
    }
    try {
      const data = await authFetch("POST", "/auth/register", { email, password, displayName });
      if (okEl) {
        okEl.textContent = data.message || "Account created. Wait for admin approval, then sign in.";
        okEl.hidden = false;
      }
      form.reset();
    } catch (err) {
      showAuthError(errEl, err.message || "Registration failed");
    }
  });
}

document.addEventListener("DOMContentLoaded", () => {
  bindLoginForm();
  bindRegisterForm();
});