/* Shared auth helpers for the admin dashboard.
   Uses its own storage keys so it never collides with the scanner app's session. */
(function () {
  var TOKEN_KEY = "admin_token";
  var USER_KEY = "admin_user";
  var LOGIN_URL = "/admin/login.html";
  var HOME_URL = "/admin/dashboard.html";

  function read(key) {
    return localStorage.getItem(key) || sessionStorage.getItem(key);
  }
  function getToken() { return read(TOKEN_KEY); }
  function getUser() {
    try { return JSON.parse(read(USER_KEY) || "null"); } catch (e) { return null; }
  }
  function isAdmin() {
    var u = getUser();
    return !!u && u.role === "Admin";
  }
  function clearSession() {
    [localStorage, sessionStorage].forEach(function (s) {
      s.removeItem(TOKEN_KEY);
      s.removeItem(USER_KEY);
    });
  }
  function saveSession(token, user, remember) {
    clearSession();
    var s = remember ? localStorage : sessionStorage;
    s.setItem(TOKEN_KEY, token);
    s.setItem(USER_KEY, JSON.stringify(user));
  }
  function requireAuth() {
    if (!getToken()) {
      window.location.replace(LOGIN_URL);
      return false;
    }
    return true;
  }
  async function authFetch(url, options) {
    options = options || {};
    var headers = Object.assign({}, options.headers || {});
    var token = getToken();
    if (token) headers["Authorization"] = "Bearer " + token;
    var res = await fetch(url, Object.assign({}, options, { headers: headers }));
    if (res.status === 401) {
      clearSession();
      window.location.replace(LOGIN_URL);
      throw new Error("Session expired. Please sign in again.");
    }
    return res;
  }
  async function signOut() {
    var token = getToken();
    clearSession();
    try {
      if (token) {
        await fetch("/api/supervisors/logout", {
          method: "POST",
          headers: { Authorization: "Bearer " + token }
        });
      }
    } catch (e) { /* session is already cleared locally */ }
    window.location.replace(LOGIN_URL);
  }

  window.Admin = {
    LOGIN_URL: LOGIN_URL,
    HOME_URL: HOME_URL,
    getToken: getToken,
    getUser: getUser,
    isAdmin: isAdmin,
    saveSession: saveSession,
    clearSession: clearSession,
    requireAuth: requireAuth,
    authFetch: authFetch,
    signOut: signOut
  };
})();
