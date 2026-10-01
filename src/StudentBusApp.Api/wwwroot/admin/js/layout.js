/* Renders the shared sidebar + admin-only guard.
   Usage: Layout.mount({ active: "dashboard" }) then Layout.requireAdmin(). */
(function () {
  // Pages we've actually built. Anything not in this set renders disabled
  // in the sidebar instead of linking to a page that doesn't exist yet.
  var BUILT_PAGES = { students: "students.html", dashboard: "dashboard.html", live: "live-operations.html", routes: "routes.html", buses: "buses.html", supervisors: "supervisors.html", trips: "trips.html" };

  var NAV = [
    { key: "dashboard", label: "Dashboard" },
    { key: "live", label: "Live Operations" },
    { key: "students", label: "Students" },
    { key: "routes", label: "Routes" },
    { key: "buses", label: "Buses" },
    { key: "supervisors", label: "Supervisors" },
    { key: "trips", label: "Trips" },
    { key: "exceptions", label: "Exceptions" },
    { key: "reports", label: "History & Reports" },
    { key: "settings", label: "Settings" }
  ];

  function navHtml(activeKey) {
    return NAV.map(function (item) {
      var href = BUILT_PAGES[item.key];
      if (!href) {
        return '<a class="disabled" href="#" tabindex="-1" aria-disabled="true">' +
          '<span class="dot"></span>' + item.label + '<span class="tag">SOON</span></a>';
      }
      var cls = item.key === activeKey ? "active" : "";
      return '<a class="' + cls + '" href="' + href + '"><span class="dot"></span>' + item.label + '</a>';
    }).join("");
  }

  function initials(name) {
    if (!name) return "?";
    var parts = name.trim().split(/\s+/);
    return (parts[0][0] + (parts[1] ? parts[1][0] : "")).toUpperCase();
  }

  function mount(opts) {
    if (!Admin.requireAuth()) return;
    var user = Admin.getUser() || {};

    var shell = document.createElement("div");
    shell.className = "shell";
    shell.innerHTML =
      '<aside class="sidebar">' +
        '<div class="brand">' +
          '<svg width="26" height="26" viewBox="0 0 30 30" fill="none" aria-hidden="true">' +
            '<rect width="30" height="30" rx="7" fill="#2f5d8a"/>' +
            '<path d="M8 19.5V12a3 3 0 0 1 3-3h8a3 3 0 0 1 3 3v7.5" stroke="#fff" stroke-width="1.6" stroke-linecap="round"/>' +
            '<path d="M8 16.5h14" stroke="#fff" stroke-width="1.6"/>' +
            '<circle cx="11.5" cy="20.5" r="1.6" fill="#fff"/><circle cx="18.5" cy="20.5" r="1.6" fill="#fff"/>' +
          '</svg>' +
          '<span>School Transportation</span>' +
        '</div>' +
        '<nav class="nav">' + navHtml(opts.active) + '</nav>' +
        '<div class="sidebar-profile">' +
          '<div class="avatar">' + initials(user.name) + '</div>' +
          '<div class="who">' +
            '<div class="name">' + (user.name || user.username || "") + '</div>' +
            '<div class="role">' + (user.role || "") + '</div>' +
          '</div>' +
          '<button id="layoutSignOut" aria-label="Sign out" title="Sign out">' +
            '<svg width="16" height="16" viewBox="0 0 16 16" fill="none"><path d="M6 2H3.5A1.5 1.5 0 0 0 2 3.5v9A1.5 1.5 0 0 0 3.5 14H6M10.5 11l3-3-3-3M13 8H6" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round"/></svg>' +
          '</button>' +
        '</div>' +
      '</aside>' +
      '<main class="main" id="mainContent"></main>';

    document.body.innerHTML = "";
    document.body.appendChild(shell);
    document.getElementById("layoutSignOut").addEventListener("click", Admin.signOut);

    return document.getElementById("mainContent");
  }

  // Blocks the page content behind an "admins only" message if the signed-in
  // user isn't an Admin. Field staff get their own operational screens
  // (not yet built) instead of the management dashboard.
  function requireAdmin(mainEl) {
    if (Admin.isAdmin()) return true;
    mainEl.innerHTML =
      '<div class="admin-only-block">' +
        '<h2>Admins only</h2>' +
        '<p>This dashboard is for administrators. Your account is signed in as a Supervisor.</p>' +
        '<button id="adminOnlySignOut">Sign out</button>' +
      '</div>';
    document.getElementById("adminOnlySignOut").addEventListener("click", Admin.signOut);
    return false;
  }

  window.Layout = { mount: mount, requireAdmin: requireAdmin };
})();
