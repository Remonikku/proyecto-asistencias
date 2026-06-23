// Archivo JavaScript principal para la inicialización y comportamiento interactivo.
// Todos los scripts están diseñados de forma directa y comentada para nivel principiante-intermedio.

document.addEventListener("DOMContentLoaded", function () {
    // 1. Inicializar menú de navegación lateral (Sidenav)
    // Se utiliza para el menú hamburguesa responsivo en móviles.
    var sidenavs = document.querySelectorAll(".sidenav");
    M.Sidenav.init(sidenavs, {
        edge: "left"
    });

    // 2. Inicializar elementos de Selección (<select>) de Materialize
    // Transforma los <select> HTML nativos en selectores interactivos estilizados.
    var selectores = document.querySelectorAll("select");
    M.FormSelect.init(selectores);

    // 3. Inicializar Modales (<div class="modal">)
    // Permite cargar ventanas emergentes sobrepuestas en pantalla de forma fluida.
    var modales = document.querySelectorAll(".modal");
    M.Modal.init(modales);

    // 4. Actualizar campos de texto (Text Fields) de forma interactiva
    // Asegura que las etiquetas <label> floten adecuadamente si los inputs ya tienen valores.
    M.updateTextFields();
});
