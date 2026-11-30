namespace GestorEquipos.Models.ViewModels.SalaVirtual
{
    // Bloque "ocupado" del calendario público — deliberadamente sin Asunto ni dueño, solo el
    // rango de horario, para no exponer el detalle de la reunión de otra persona.
    public class SalaVirtualOcupacionViewModel
    {
        public DateTime Inicio { get; set; }
        public DateTime Fin { get; set; }
    }
}
