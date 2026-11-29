(function () {
    "use strict";

    const estadosConfig = {
        "pendiente": {
            texto: "Pendiente",
            clase: "solicitudes-badge-pendiente",
            seguimiento: "Tu solicitud está registrada y pendiente de revisión por el equipo de la Fundación."
        },
        "en-atencion": {
            texto: "En atención",
            clase: "solicitudes-badge-en-atencion",
            seguimiento: "Tu solicitud está siendo atendida por el equipo de la Fundación."
        },
        "atendida": {
            texto: "Atendida",
            clase: "solicitudes-badge-atendida",
            seguimiento: "Tu solicitud fue atendida. Si necesitas seguir recibiendo acompañamiento, puedes realizar una nueva solicitud cuando lo consideres."
        }
    };

    const pagina = document.querySelector(".solicitudes-page");
    const urls = {
        listar: pagina.dataset.urlListar,
        detalle: pagina.dataset.urlDetalle,
        crear: pagina.dataset.urlCrear
    };

    let solicitudes = [];
    let filtroActual = "todas";
    let errorCarga = "";
    let enviando = false;
    let reabrirEdicion = false;
    let textoPendiente = "";

    const elementos = {
        contenedor: document.getElementById("contenedorSolicitudes"),
        estadoVacio: document.getElementById("estadoVacio"),
        tituloEstadoVacio: document.getElementById("tituloEstadoVacio"),
        mensajeEstadoVacio: document.getElementById("mensajeEstadoVacio"),
        resumenTotal: document.getElementById("resumenTotal"),
        resumenPendientes: document.getElementById("resumenPendientes"),
        resumenAtencion: document.getElementById("resumenAtencion"),
        resumenAtendidas: document.getElementById("resumenAtendidas"),
        filtros: document.querySelectorAll(".solicitudes-filter"),
        formulario: document.getElementById("formNuevaSolicitud"),
        descripcion: document.getElementById("descripcionSolicitud"),
        contador: document.getElementById("contadorCaracteres"),
        errorDescripcion: document.getElementById("errorDescripcion"),
        resumenConfirmacion: document.getElementById("resumenConfirmacion"),
        btnConfirmarEnvio: document.getElementById("btnConfirmarEnvio"),
        detalleTitulo: document.getElementById("tituloDetalleSolicitud"),
        detalleEstado: document.getElementById("detalleEstado"),
        detalleActualizacion: document.getElementById("detalleActualizacion"),
        detalleNumero: document.getElementById("detalleNumero"),
        detalleFecha: document.getElementById("detalleFecha"),
        detalleDescripcion: document.getElementById("detalleDescripcion"),
        detalleSeguimiento: document.getElementById("detalleInformacionSeguimiento"),
        toast: document.getElementById("toastNotificacion"),
        toastTitulo: document.getElementById("toastTitulo"),
        toastMensaje: document.getElementById("toastMensaje")
    };

    const modalNuevaEl = document.getElementById("modalNuevaSolicitud");
    const modalConfirmarEl = document.getElementById("modalConfirmarEnvio");
    const modalNuevaSolicitud = new bootstrap.Modal(modalNuevaEl);
    const modalConfirmarEnvio = new bootstrap.Modal(modalConfirmarEl);
    const modalDetalleSolicitud = new bootstrap.Modal("#modalDetalleSolicitud");
    const toastNotificacion = bootstrap.Toast.getOrCreateInstance(elementos.toast, { delay: 4500 });

    /* ---------- Utilidades ---------- */

    function escapeHtml(texto) {
        const div = document.createElement("div");
        div.textContent = texto ?? "";
        return div.innerHTML;
    }

    function tokenAntiforgery() {
        const campo = document.querySelector('#solicitudes-antiforgery input[name="__RequestVerificationToken"]');
        return campo ? campo.value : "";
    }

    function configEstado(solicitud) {
        return estadosConfig[solicitud.clave] ?? {
            texto: solicitud.estado,
            clase: "solicitudes-badge-cerrada",
            seguimiento: ""
        };
    }

    async function pedirJson(url, opciones) {
        const respuesta = await fetch(url, { credentials: "same-origin", ...opciones });

        // Sesión vencida: el servidor redirige al ingreso.
        if (respuesta.redirected) {
            window.location.reload();
            throw new Error("Tu sesión finalizó. Ingresa nuevamente.");
        }

        let datos = null;
        try {
            datos = await respuesta.json();
        } catch {
            // La respuesta no trae cuerpo JSON.
        }

        if (!respuesta.ok) {
            throw new Error((datos && datos.mensaje) || "No se pudo completar la operación.");
        }

        return datos;
    }

    function mostrarToast(tipo, titulo, mensaje) {
        elementos.toast.classList.remove("is-success", "is-error");
        if (tipo) elementos.toast.classList.add(tipo);
        elementos.toastTitulo.textContent = titulo;
        elementos.toastMensaje.textContent = mensaje;
        toastNotificacion.show();
    }

    /* ---------- Listado ---------- */

    function crearTarjetaSolicitud(solicitud) {
        const estado = configEstado(solicitud);
        const article = document.createElement("article");
        article.className = "solicitudes-card";
        article.dataset.id = solicitud.idSolicitud;

        const profesional = solicitud.tieneProfesional
            ? `<span><strong>Profesional:</strong> ${escapeHtml(solicitud.profesional)}</span>`
            : "";

        article.innerHTML = `
            <div class="solicitudes-card-main">
                <div class="solicitudes-card-top">
                    <span class="solicitudes-number">${escapeHtml(solicitud.codigo)}</span>
                    <span class="solicitudes-badge ${estado.clase}">${escapeHtml(estado.texto)}</span>
                </div>
                <p class="solicitudes-card-description">${escapeHtml(solicitud.descripcion)}</p>
                <div class="solicitudes-card-meta">
                    <span><strong>Enviada:</strong> ${escapeHtml(solicitud.fecha)}</span>
                    ${profesional}
                </div>
            </div>
            <div class="solicitudes-card-actions">
                <button type="button" class="btn solicitudes-btn-outline" data-accion="detalle">Ver detalles</button>
            </div>
        `;

        article.querySelector('[data-accion="detalle"]')
            .addEventListener("click", () => abrirDetalle(solicitud.idSolicitud));

        return article;
    }

    function obtenerFiltradas() {
        if (filtroActual === "todas") return solicitudes;
        return solicitudes.filter(s => s.clave === filtroActual);
    }

    function actualizarResumen() {
        elementos.resumenTotal.textContent = solicitudes.length;
        elementos.resumenPendientes.textContent = solicitudes.filter(s => s.clave === "pendiente").length;
        elementos.resumenAtencion.textContent = solicitudes.filter(s => s.clave === "en-atencion").length;
        elementos.resumenAtendidas.textContent = solicitudes.filter(s => s.clave === "atendida").length;
    }

    function renderizarSolicitudes() {
        const filtradas = obtenerFiltradas();
        const mostrarVacio = filtradas.length === 0 || errorCarga !== "";

        elementos.contenedor.innerHTML = "";
        elementos.contenedor.classList.toggle("d-none", mostrarVacio);
        elementos.estadoVacio.classList.toggle("d-none", !mostrarVacio);

        if (errorCarga) {
            elementos.tituloEstadoVacio.textContent = "No pudimos cargar tus solicitudes";
            elementos.mensajeEstadoVacio.textContent = errorCarga;
        } else if (filtroActual === "todas" && solicitudes.length === 0) {
            elementos.tituloEstadoVacio.textContent = "Aún no tienes solicitudes";
            elementos.mensajeEstadoVacio.textContent = "Cuando realices tu primera solicitud, podrás consultarla y su seguimiento desde este espacio.";
        } else if (filtradas.length === 0) {
            elementos.tituloEstadoVacio.textContent = "No encontramos solicitudes con este filtro";
            elementos.mensajeEstadoVacio.textContent = "Intenta consultar otra categoría o crea una nueva solicitud de acompañamiento.";
        }

        if (!mostrarVacio) {
            filtradas.forEach(s => elementos.contenedor.appendChild(crearTarjetaSolicitud(s)));
        }

        actualizarResumen();
    }

    async function cargarSolicitudes() {
        try {
            solicitudes = await pedirJson(urls.listar);
            errorCarga = "";
        } catch (error) {
            solicitudes = [];
            errorCarga = error.message;
        }
        renderizarSolicitudes();
    }

    /* ---------- Detalle ---------- */

    async function abrirDetalle(id) {
        try {
            const solicitud = await pedirJson(`${urls.detalle}?idSolicitud=${encodeURIComponent(id)}`);
            const estado = configEstado(solicitud);

            elementos.detalleTitulo.textContent = `Solicitud ${solicitud.codigo}`;
            elementos.detalleEstado.textContent = estado.texto;
            elementos.detalleEstado.className = `solicitudes-badge ${estado.clase}`;
            elementos.detalleActualizacion.textContent = "";
            elementos.detalleNumero.textContent = solicitud.codigo;
            elementos.detalleFecha.textContent = solicitud.fecha;
            elementos.detalleDescripcion.textContent = solicitud.descripcion;

            let seguimiento = `<strong>Seguimiento:</strong> ${escapeHtml(estado.seguimiento)}`;
            if (solicitud.tieneProfesional) {
                seguimiento += `<br><strong>Profesional asignado:</strong> ${escapeHtml(solicitud.profesional)}`;
                if (solicitud.asignadoEl) {
                    seguimiento += ` (desde el ${escapeHtml(solicitud.asignadoEl)})`;
                }
            }
            elementos.detalleSeguimiento.innerHTML = seguimiento;

            modalDetalleSolicitud.show();
        } catch (error) {
            mostrarToast("is-error", "No se pudo abrir la solicitud", error.message);
        }
    }

    /* ---------- Nueva solicitud ---------- */

    function validarDescripcion() {
        const valor = elementos.descripcion.value.trim();
        const esValido = valor.length >= 10;

        elementos.descripcion.classList.toggle("is-invalid", !esValido);
        elementos.errorDescripcion.classList.toggle("d-none", esValido);

        return esValido;
    }

    function limpiarFormulario() {
        elementos.formulario.reset();
        elementos.contador.textContent = "0";
        elementos.descripcion.classList.remove("is-invalid");
        elementos.errorDescripcion.classList.add("d-none");
    }

    elementos.filtros.forEach(boton => {
        boton.addEventListener("click", () => {
            filtroActual = boton.dataset.filter;
            elementos.filtros.forEach(b => b.classList.toggle("is-active", b === boton));
            renderizarSolicitudes();
        });
    });

    elementos.descripcion.addEventListener("input", () => {
        elementos.contador.textContent = String(elementos.descripcion.value.length);
        if (elementos.descripcion.classList.contains("is-invalid")) validarDescripcion();
    });

    elementos.descripcion.addEventListener("blur", validarDescripcion);

    elementos.formulario.addEventListener("submit", evento => {
        evento.preventDefault();

        if (!validarDescripcion()) {
            mostrarToast("is-error", "Revisa tu solicitud", "Por favor, cuéntanos brevemente en qué necesitas apoyo antes de enviar.");
            elementos.descripcion.focus();
            return;
        }

        textoPendiente = elementos.descripcion.value.trim();
        elementos.resumenConfirmacion.textContent = textoPendiente;
        reabrirEdicion = true;

        // Se abre la confirmación cuando termina de cerrarse el formulario.
        modalNuevaEl.addEventListener("hidden.bs.modal", () => modalConfirmarEnvio.show(), { once: true });
        modalNuevaSolicitud.hide();
    });

    // "Volver a revisar" (o cerrar la confirmación) devuelve al formulario con el texto intacto.
    modalConfirmarEl.addEventListener("hidden.bs.modal", () => {
        if (reabrirEdicion) {
            reabrirEdicion = false;
            modalNuevaSolicitud.show();
        }
    });

    elementos.btnConfirmarEnvio.addEventListener("click", async () => {
        if (enviando) return;
        enviando = true;
        elementos.btnConfirmarEnvio.disabled = true;

        try {
            await pedirJson(urls.crear, {
                method: "POST",
                headers: {
                    "Content-Type": "application/x-www-form-urlencoded",
                    "X-CSRF-TOKEN": tokenAntiforgery()
                },
                body: new URLSearchParams({ descripcion: textoPendiente })
            });

            reabrirEdicion = false;
            modalConfirmarEnvio.hide();
            limpiarFormulario();

            filtroActual = "todas";
            elementos.filtros.forEach(b => b.classList.toggle("is-active", b.dataset.filter === "todas"));
            await cargarSolicitudes();

            mostrarToast("is-success", "Solicitud enviada", "Tu solicitud fue registrada correctamente. Puedes consultar su estado en el historial.");
        } catch (error) {
            mostrarToast("is-error", "No se pudo enviar", error.message);
        } finally {
            enviando = false;
            elementos.btnConfirmarEnvio.disabled = false;
        }
    });

    cargarSolicitudes();
})();