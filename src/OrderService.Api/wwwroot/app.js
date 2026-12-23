const itemsContainer = document.getElementById("items-container");
const orderForm = document.getElementById("order-form");
const ordersTbody = document.getElementById("orders-tbody");
const orderDetail = document.getElementById("order-detail");
const eventLog = document.getElementById("event-log");
const signalrStatus = document.getElementById("signalr-status");
const formFeedback = document.getElementById("form-feedback");

let selectedOrderId = null;

function formatCurrency(amount) {
  return new Intl.NumberFormat("vi-VN", { style: "currency", currency: "VND" }).format(amount);
}

function addItemRow(name = "", quantity = 1, unitPrice = 150000) {
  const row = document.createElement("div");
  row.className = "item-row";
  row.innerHTML = `
    <input type="text" class="item-name" placeholder="Tên sản phẩm" required value="${name}" />
    <input type="number" class="item-qty" min="1" required value="${quantity}" />
    <input type="number" class="item-price" min="0" step="1000" required value="${unitPrice}" />
    <button type="button" class="btn btn-danger btn-sm remove-item" title="Xóa">×</button>
  `;
  row.querySelector(".remove-item").addEventListener("click", () => {
    if (itemsContainer.children.length > 1) {
      row.remove();
    }
  });
  itemsContainer.appendChild(row);
}

function statusPill(status) {
  const key = String(status).toLowerCase();
  return `<span class="pill pill-${key}">${status}</span>`;
}

function appendLog(text) {
  const li = document.createElement("li");
  const time = new Date().toLocaleTimeString("vi-VN");
  li.textContent = `[${time}] ${text}`;
  eventLog.prepend(li);
  while (eventLog.children.length > 40) {
    eventLog.lastElementChild.remove();
  }
}

async function loadOrders() {
  const res = await fetch("/api/orders");
  if (!res.ok) return;
  const orders = await res.json();
  ordersTbody.innerHTML = "";

  for (const order of orders) {
    const tr = document.createElement("tr");
    const requeueBtn = order.status === "Failed"
      ? `<button class="btn btn-secondary btn-sm requeue-btn" data-id="${order.id}">Gửi lại</button>`
      : "";

    tr.innerHTML = `
      <td><code>${order.orderCode}</code></td>
      <td>${escapeHtml(order.customerName)}</td>
      <td>${formatCurrency(order.totalAmount)}</td>
      <td>${statusPill(order.status)}</td>
      <td>${order.retryCount}</td>
      <td>
        <button class="btn btn-secondary btn-sm view-btn" data-id="${order.id}">Chi tiết</button>
        ${requeueBtn}
      </td>
    `;
    ordersTbody.appendChild(tr);
  }

  ordersTbody.querySelectorAll(".view-btn").forEach((btn) => {
    btn.addEventListener("click", () => selectOrder(btn.dataset.id));
  });
  ordersTbody.querySelectorAll(".requeue-btn").forEach((btn) => {
    btn.addEventListener("click", () => requeueOrder(btn.dataset.id));
  });

  if (selectedOrderId) {
    await selectOrder(selectedOrderId);
  }
}

async function selectOrder(id) {
  selectedOrderId = id;
  const res = await fetch(`/api/orders/${id}`);
  if (!res.ok) return;
  const order = await res.json();

  const itemsHtml = order.items
    .map((i) => `<li>${escapeHtml(i.productName)} × ${i.quantity} — ${formatCurrency(i.lineTotal)}</li>`)
    .join("");
  const historyHtml = order.history
    .map((h) => `<li>${statusPill(h.status)} <strong>${new Date(h.changedAtUtc).toLocaleTimeString("vi-VN")}</strong> — ${escapeHtml(h.message)}</li>`)
    .join("");

  orderDetail.innerHTML = `
    <div>
      <p><strong>Mã đơn:</strong> <code>${order.orderCode}</code> · ${statusPill(order.status)}</p>
      <p><strong>Khách hàng:</strong> ${escapeHtml(order.customerName)} — <strong>Địa chỉ:</strong> ${escapeHtml(order.shippingAddress)}</p>
      ${order.failureReason ? `<p style="color:#fca5a5;"><strong>Lý do lỗi:</strong> ${escapeHtml(order.failureReason)}</p>` : ""}
      <p><strong>Sản phẩm:</strong></p>
      <ul>${itemsHtml}</ul>
      <p><strong>Lịch sử trạng thái:</strong></p>
      <ul class="timeline">${historyHtml}</ul>
    </div>
  `;
}

async function requeueOrder(id) {
  const res = await fetch(`/api/orders/${id}/requeue`, { method: "POST" });
  if (res.ok) {
    appendLog(`Đã đẩy lại đơn ${id} vào hàng đợi xử lý.`);
    await loadOrders();
  }
}

function escapeHtml(value) {
  return String(value ?? "")
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;");
}

document.querySelectorAll("[data-preset]").forEach((btn) => {
  btn.addEventListener("click", () => {
    const type = btn.dataset.preset;
    itemsContainer.innerHTML = "";
    if (type === "normal") {
      document.getElementById("customer-name").value = "Nguyễn Thành Long";
      document.getElementById("shipping-address").value = "Quyết Thắng, TP. Thái Nguyên";
      document.getElementById("order-note").value = "Giao giờ hành chính";
      addItemRow("Bàn phím cơ K8", 1, 1450000);
      addItemRow("Chuột không dây", 2, 350000);
    } else if (type === "transient") {
      document.getElementById("customer-name").value = "Khách Test [transient]";
      document.getElementById("shipping-address").value = "ICTU, Thái Nguyên";
      document.getElementById("order-note").value = "Thí nghiệm lỗi tạm thời ở lần thử 1, thành công ở lần thử 2";
      addItemRow("Tai nghe kiểm âm", 1, 890000);
    } else if (type === "fail") {
      document.getElementById("customer-name").value = "Khách Test [fail]";
      document.getElementById("shipping-address").value = "ICTU, Thái Nguyên";
      document.getElementById("order-note").value = "Thí nghiệm lỗi nghiệp vụ -> chuyển sang Dead-Letter Queue";
      addItemRow("Router WiFi 6", 1, 1200000);
    }
  });
});

document.getElementById("add-item-btn").addEventListener("click", () => addItemRow("", 1, 100000));
document.getElementById("refresh-btn").addEventListener("click", loadOrders);

orderForm.addEventListener("submit", async (e) => {
  e.preventDefault();
  formFeedback.textContent = "Đang gửi đơn hàng...";

  const items = Array.from(itemsContainer.querySelectorAll(".item-row")).map((row) => ({
    productName: row.querySelector(".item-name").value.trim(),
    quantity: Number(row.querySelector(".item-qty").value),
    unitPrice: Number(row.querySelector(".item-price").value)
  }));

  const payload = {
    customerName: document.getElementById("customer-name").value.trim(),
    shippingAddress: document.getElementById("shipping-address").value.trim(),
    note: document.getElementById("order-note").value.trim() || null,
    items
  };

  const res = await fetch("/api/orders", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(payload)
  });

  if (!res.ok) {
    formFeedback.textContent = "Không thể tạo đơn hàng. Vui lòng kiểm tra lại dữ liệu.";
    return;
  }

  const created = await res.json();
  formFeedback.textContent = `Đã tạo đơn ${created.orderCode} (${created.status}).`;
  selectedOrderId = created.id;
  await loadOrders();
});

async function startSignalR() {
  if (!window.signalR) {
    signalrStatus.textContent = "SignalR: Fallback Polling";
    return;
  }

  try {
    const cfgRes = await fetch("/api/config");
    const cfg = await cfgRes.json();

    const connection = new signalR.HubConnectionBuilder()
      .withUrl(cfg.notificationHubUrl)
      .withAutomaticReconnect()
      .build();

    connection.on("OrderStatusChanged", async (evt) => {
      appendLog(`${evt.orderCode}: ${evt.previousStatus} -> ${evt.newStatus} (${evt.message})`);
      await loadOrders();
    });

    connection.onreconnecting(() => {
      signalrStatus.className = "pill pill-warn";
      signalrStatus.textContent = "SignalR: Đang kết nối lại...";
    });
    connection.onreconnected(() => {
      signalrStatus.className = "pill pill-ok";
      signalrStatus.textContent = "SignalR: Đã kết nối realtime";
    });
    connection.onclose(() => {
      signalrStatus.className = "pill pill-err";
      signalrStatus.textContent = "SignalR: Mất kết nối";
    });

    await connection.start();
    signalrStatus.className = "pill pill-ok";
    signalrStatus.textContent = "SignalR: Đã kết nối realtime";
    appendLog(`Đã kết nối tới NotificationHub (${cfg.notificationHubUrl})`);
  } catch (err) {
    signalrStatus.className = "pill pill-warn";
    signalrStatus.textContent = "SignalR: Chưa sẵn sàng (Polling 5s)";
    appendLog("Không kết nối được NotificationService, dùng polling dự phòng.");
  }
}

addItemRow("Laptop Stand Nhôm", 1, 320000);
loadOrders();
startSignalR();
setInterval(loadOrders, 5000);
