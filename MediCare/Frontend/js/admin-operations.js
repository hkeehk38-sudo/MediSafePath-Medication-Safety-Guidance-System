(() => {
  const $ = id => document.getElementById(id);
  const esc = value => String(value ?? "—").replace(/[&<>"']/g, c => ({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;", "'":"&#39;"}[c]));
  let auditPage = 1;
  async function loadEmail() {
    const data = await Api.get("/api/admin/notifications/email-status");
    $("emailPending").textContent = data.pending ?? 0; $("emailProcessing").textContent = data.processing ?? 0;
    $("emailSent").textContent = data.sent ?? 0; $("emailFailed").textContent = data.failed ?? 0;
    const rows = data.recentFailures || [];
    $("failedEmailRows").innerHTML = rows.length ? rows.map(x => `<tr><td>${esc(x.type)}</td><td>${esc(x.attempts)}</td><td>${esc(x.lastError)}</td><td>${esc(new Date(x.createdAtUtc).toLocaleString())}</td><td><button class="btn btn-sm js-retry-email" data-id="${esc(x.id)}">Retry</button></td></tr>`).join("") : '<tr><td colspan="5" class="cell-muted">No failed email deliveries.</td></tr>';
  }
  async function loadAdmins() {
    const data = await Api.get("/api/admin/admins"); const rows = Array.isArray(data) ? data : (data.items || []);
    $("adminRows").innerHTML = rows.length ? rows.map(x => `<tr><td>${esc(x.fullName)}</td><td>${esc(x.email)}</td><td>${x.isActive ? '<span class="badge badge-active">Active</span>' : '<span class="badge">Inactive</span>'}</td><td>${esc(new Date(x.createdAtUtc).toLocaleDateString())}</td><td>${x.isCurrentUser ? 'Current account' : `<button class="btn btn-sm js-toggle-admin" data-id="${esc(x.userId)}" data-active="${x.isActive}">${x.isActive ? 'Deactivate' : 'Activate'}</button>`}</td></tr>`).join("") : '<tr><td colspan="5">No administrator accounts found.</td></tr>';
  }
  async function loadAudit(reset=false) {
    if (reset) auditPage=1;
    const entityType=$("auditEntity").value.trim(); const data=await Api.get("/api/audit-logs",{page:auditPage,pageSize:20,entityType});
    const rows=data.items || data.results || [];
    const html=rows.map(x=>`<tr><td>${esc(new Date(x.occurredAtUtc).toLocaleString())}</td><td>${esc(x.actorName)}</td><td>${esc(x.action)}</td><td>${esc(x.entityType)} / ${esc(x.entityId)}</td><td>${esc(x.details)}</td><td>${esc(x.ipAddress)}</td></tr>`).join("");
    $("auditRows").innerHTML = reset ? (html || '<tr><td colspan="6">No audit events found.</td></tr>') : $("auditRows").innerHTML + html;
    $("loadMoreAudit").disabled = rows.length < 20; auditPage++;
  }
  async function refresh() { for (const fn of [loadEmail,loadAdmins,()=>loadAudit(true)]) { try { await fn(); } catch(e) { console.error(e); if(window.MediCare?.toast) MediCare.toast(e.message,"error"); } } }
  document.addEventListener("click", async e=>{
    const retry=e.target.closest(".js-retry-email"); if(retry){retry.disabled=true;try{await Api.post(`/api/admin/notifications/email/${retry.dataset.id}/retry`);if(window.MediCare?.toast)MediCare.toast("Email queued for retry.");await loadEmail();}catch(err){retry.disabled=false;alert(err.message);}return;}
    const toggle=e.target.closest(".js-toggle-admin");if(toggle){const active=toggle.dataset.active==="true";if(!confirm(`${active?"Deactivate":"Activate"} this administrator account?`))return;toggle.disabled=true;try{await Api.post(`/api/admin/admins/${toggle.dataset.id}/${active?"deactivate":"activate"}`);await loadAdmins();}catch(err){toggle.disabled=false;alert(err.message);}}
  });
  $("createAdminForm").addEventListener("submit",async e=>{e.preventDefault();const btn=e.submitter;btn.disabled=true;try{const result=await Api.post("/api/admin/admins",{fullName:$("adminName").value.trim(),email:$("adminEmail").value.trim()});e.target.reset();alert(result.invitationEmailSent?"Administrator invitation sent.":"Administrator created. Invitation email was not sent; check email configuration.");await loadAdmins();}catch(err){alert(err.message);}finally{btn.disabled=false;}});
  $("refreshAll").addEventListener("click",refresh);$("filterAudit").addEventListener("click",()=>loadAudit(true));$("loadMoreAudit").addEventListener("click",()=>loadAudit(false));
  document.addEventListener("DOMContentLoaded",()=>{if(Auth.require("Admin"))refresh();});
})();