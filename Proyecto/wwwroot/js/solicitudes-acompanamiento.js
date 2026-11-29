/* ============================================================
   Gestión de solicitudes de acompañamiento — interacciones UI
   Filtros: recargan la página con los parámetros (el servidor filtra y pagina).
   Detalle: se consulta por fetch.
   Acciones: se envían por POST con el formulario #saFormAccion.
   ============================================================ */

(function () {
  "use strict";

  const $ = (sel, ctx) => (ctx || document).querySelector(sel);
  const $$ = (sel, ctx) => Array.from((ctx || document).querySelectorAll(sel));

  function escapeHtml(str) {
    return String(str == null ? "" : str)
      .replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;").replace(/'/g, "&#39;");
  }

  const pagina = $(".sa-page");
  if (!pagina) return;

  const urlDetalle = pagina.dataset.urlDetalle;
  const urlEstado = pagina.dataset.urlEstado;
  const urlCaso = pagina.dataset.urlCaso;
  const PREFIJO = "SOL-";

  /* ============================================================
     ALERTAS
     ============================================================ */
  function mostrarAlerta(tipo, titulo, mensaje) {
    const el = $(tipo === "exito" ? "#saAlertaExito" : "#saAlertaError");
    if (!el) return;
    el.querySelector("strong").textContent = titulo;
    el.querySelector(".sa-alert-msg").textContent = mensaje;
    el.classList.remove("d-none");
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  function ocultarAlertaError() {
    const el = $("#saAlertaError");
    if (el) el.classList.add("d-none");
  }

  $$(".sa-alert-close").forEach(function (btn) {
    btn.addEventListener("click", function () {
      btn.closest(".sa-alert").classList.add("d-none");
    });
  });

  /* ============================================================
     FILTROS (recargan la página con los parámetros)
     ============================================================ */
  const filtroEstado = $("#saFiltroEstado");
  const filtroTexto = $("#saBusqueda");
  const filtroDesde = $("#saFechaDesde");
  const filtroHasta = $("#saFechaHasta");
  let navegando = false;

  function fechasValidas() {
    if (filtroDesde && filtroHasta && filtroDesde.value && filtroHasta.value
        && filtroDesde.value > filtroHasta.value) {
      mostrarAlerta("error", "Rango de fechas inválido",
        "La fecha inicial no puede ser posterior a la fecha final.");
      return false;
    }
    ocultarAlertaError();
    return true;
  }

  function aplicarFiltros(estado) {
    if (navegando || !fechasValidas()) return;
    navegando = true;

    const params = new URLSearchParams();
    const idEstado = estado !== undefined ? estado : (filtroEstado ? filtroEstado.value : "");
    const texto = filtroTexto ? filtroTexto.value.trim() : "";

    if (idEstado) params.set("estado", idEstado);
    if (texto) params.set("busqueda", texto);
    if (filtroDesde && filtroDesde.value) params.set("desde", filtroDesde.value);
    if (filtroHasta && filtroHasta.value) params.set("hasta", filtroHasta.value);

    const qs = params.toString();
    window.location.href = window.location.pathname + (qs ? "?" + qs : "");
  }

  [filtroEstado, filtroTexto, filtroDesde, filtroHasta].forEach(function (el) {
    if (el) el.addEventListener("change", function () { aplicarFiltros(); });
  });

  if (filtroTexto) {
    filtroTexto.addEventListener("keydown", function (ev) {
      if (ev.key === "Enter") {
        ev.preventDefault();
        aplicarFiltros();
      }
    });
  }

  $$(".sa-chip").forEach(function (chip) {
    chip.addEventListener("click", function () {
      aplicarFiltros(chip.dataset.estado || "");
    });
  });

  const btnLimpiar = $("#saBtnLimpiar");
  if (btnLimpiar) {
    btnLimpiar.addEventListener("click", function () {
      window.location.href = window.location.pathname;
    });
  }

  /* ============================================================
     MODAL DE DETALLE
     ============================================================ */
  const modalDetalleEl = $("#saModalDetalle");
  const modalDetalle = modalDetalleEl && window.bootstrap ? new bootstrap.Modal(modalDetalleEl) : null;

  function llenarDetalle(d) {
    $("#dId").textContent = d.codigo;
    $("#dEstadoBadge").innerHTML =
      '<span class="sa-badge ' + escapeHtml(d.claseEstado) + '"><span class="b-dot"></span>' +
      escapeHtml(d.estado) + "</span>";
    $("#dNombre").textContent = d.usuario;
    $("#dIdentificador").textContent = d.cedula;
    $("#dFechaEnvio").textContent = d.fechaEnvio;
    $("#dEstadoTexto").textContent = d.estado;
    $("#dDescripcion").textContent = d.descripcion;

    $("#dAttInfo").innerHTML = d.tieneCaso
      ? '<div class="sa-kv">' +
        '<div><div class="k">Caso asociado</div><div class="val">' + escapeHtml(d.codigoCaso) + "</div></div>" +
        '<div><div class="k">Profesional asignado</div><div class="val">' + escapeHtml(d.profesional || "—") + "</div></div>" +
        '<div><div class="k">Fecha de asignación</div><div class="val">' + escapeHtml(d.asignadoEl || "—") + "</div></div>" +
        "</div>"
      : '<p class="mb-0" style="font-size:13px;color:var(--sa-text-2)">Esta solicitud aún no tiene un caso asociado.</p>';

    // Las acciones disponibles las define el servidor.
    $$("#saModalDetalle [data-sa-accion]").forEach(function (btn) {
      btn.disabled = d.accionesPermitidas.indexOf(btn.dataset.saAccion) === -1;
    });
    $$("#saModalDetalle [data-sa-abrir-confirm]").forEach(function (btn) {
      btn.dataset.solicitudId = d.idSolicitud;
    });
    $("#dBtnAtender").classList.toggle("d-none", d.clave !== "pendiente");
  }

  async function abrirDetalle(id) {
    try {
      const res = await fetch(urlDetalle + "?idSolicitud=" + encodeURIComponent(id), {
        headers: { Accept: "application/json" },
        credentials: "same-origin"
      });
      if (res.status === 404) {
        mostrarAlerta("error", "Solicitud no encontrada",
          "La solicitud ya no existe. Actualiza la página.");
        return;
      }
      if (!res.ok) throw new Error("detalle");

      llenarDetalle(await res.json());
      if (modalDetalle) modalDetalle.show();
    } catch (e) {
      mostrarAlerta("error", "No se pudo cargar el detalle",
        "Intenta nuevamente en unos momentos.");
    }
  }

  /* ============================================================
     MODAL DE CONFIRMACIÓN
     ============================================================ */
  const modalConfirmEl = $("#saModalConfirmar");
  const modalConfirm = modalConfirmEl && window.bootstrap ? new bootstrap.Modal(modalConfirmEl) : null;
  const selectorBox = $("#saSelectorSolicitud");
  const selectSolicitud = $("#saSelectSolicitud");
  const btnConfirmar = $("#saConfirmAceptar");
  const estadoAccion = { solicitudId: "", accion: null };

  const ACCIONES = {
    pendiente:   { btn: "Marcar como pendiente", msg: "La solicitud volverá al estado «Pendiente»." },
    en_atencion: { btn: "Marcar en atención",    msg: "La solicitud pasará al estado «En atención»." },
    atendida:    { btn: "Marcar como atendida",  msg: "La solicitud se cerrará como «Atendida»." },
    caso:        { btn: "Crear caso asociado",   msg: "Se creará un caso «Abierto» asignado a ti y vinculado a esta solicitud, que pasará a «En atención»." }
  };

  function abrirConfirmacion(accion, solicitudId) {
    const cfg = ACCIONES[accion];
    if (!cfg || !modalConfirm) return;

    // Sin solicitud seleccionada (botón del encabezado): se elige de la lista.
    const usaSelector = accion === "caso" && !solicitudId;

    estadoAccion.accion = accion;
    estadoAccion.solicitudId = solicitudId || "";

    $("#saConfirmTitulo").textContent = cfg.btn;
    $("#saConfirmMensaje").textContent = cfg.msg;
    $("#saConfirmSolicitud").textContent = solicitudId ? PREFIJO + solicitudId : "";
    $("#saConfirmLinea").classList.toggle("d-none", usaSelector);
    selectorBox.classList.toggle("d-none", !usaSelector);

    btnConfirmar.textContent = cfg.btn;
    btnConfirmar.className = accion === "caso" || accion === "atendida"
      ? "sa-btn sa-btn-primary"
      : "sa-btn sa-btn-outline";
    btnConfirmar.disabled = usaSelector && !selectSolicitud.value;

    modalConfirm.show();
  }

  if (selectSolicitud) {
    selectSolicitud.addEventListener("change", function () {
      btnConfirmar.disabled = !selectSolicitud.value;
    });
  }

  btnConfirmar.addEventListener("click", function () {
    const accion = estadoAccion.accion;
    const form = $("#saFormAccion");
    const id = estadoAccion.solicitudId
      || (!selectorBox.classList.contains("d-none") ? selectSolicitud.value : "");

    if (!ACCIONES[accion] || !id || !form) return;

    form.querySelector('[name="idSolicitud"]').value = id;
    form.querySelector('[name="returnUrl"]').value = window.location.pathname + window.location.search;

    if (accion === "caso") {
      form.action = urlCaso;
    } else {
      form.action = urlEstado;
      form.querySelector('[name="idEstadoSolicitud"]').value =
        form.getAttribute("data-estado-id-" + accion) || "";
    }

    btnConfirmar.disabled = true;
    form.submit();
  });

  /* ============================================================
     EVENTOS DE BOTONES (delegación)
     ============================================================ */
  document.addEventListener("click", function (ev) {
    const btnDetalle = ev.target.closest("[data-sa-ver-detalle]");
    if (btnDetalle) {
      const tr = btnDetalle.closest("tr.sa-row");
      if (tr) abrirDetalle(tr.dataset.id);
      return;
    }

    const btnAccion = ev.target.closest("[data-sa-abrir-confirm]");
    if (btnAccion) {
      abrirConfirmacion(btnAccion.dataset.saAbrirConfirm, btnAccion.dataset.solicitudId);
    }
  });
})();