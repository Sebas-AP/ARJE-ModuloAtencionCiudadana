using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using ARJE.Api.DTOs.Indicadores;
using ARJE.Api.Entidades.Enums;

namespace ARJE.Api.Servicios;

public class ClasificadorNvidiaService : IClasificadorService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ClasificadorNvidiaService> _logger;

    private static readonly string[] Categorias = new[]
    {
        "Agua contaminada o sucia",
        "Baja presion del agua",
        "Falta de abastecimiento",
        "Fuga domiciliaria",
        "Fuga en via publica",
        "Hundimiento o socavon por fuga",
        "Instalacion rota",
        "Medidor dañado",
        "Otro",
        "Registro dañado o sin tapa",
        "Suministro intermitente",
        "Uso indevido"
    };

    private static readonly Dictionary<string, TipoProblema> MapeoCategoriaAEnum = new(StringComparer.OrdinalIgnoreCase)
    {
        { "Agua contaminada o sucia", TipoProblema.Otro },
        { "Baja presion del agua", TipoProblema.FaltaAbastecimiento },
        { "Falta de abastecimiento", TipoProblema.FaltaAbastecimiento },
        { "Fuga domiciliaria", TipoProblema.Fuga },
        { "Fuga en via publica", TipoProblema.Fuga },
        { "Hundimiento o socavon por fuga", TipoProblema.Fuga },
        { "Instalacion rota", TipoProblema.InstalacionRota },
        { "Medidor dañado", TipoProblema.InstalacionRota },
        { "Otro", TipoProblema.Otro },
        { "Registro dañado o sin tapa", TipoProblema.InstalacionRota },
        { "Suministro intermitente", TipoProblema.FaltaAbastecimiento },
        { "Uso indevido", TipoProblema.UsoIndebido }
    };

    private const string ModeloPorDefecto = "nvidia/nemotron-3.5-bolt-e4b";

    private readonly string? _apiKey;
    private readonly string _modelo;

    public ClasificadorNvidiaService(HttpClient httpClient, IConfiguration configuration, ILogger<ClasificadorNvidiaService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;

        _apiKey = _configuration["NvidiaApiKey"];
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            _apiKey = Environment.GetEnvironmentVariable("NVIDIA_API_KEY");
        }

        var modelo = _configuration["NvidiaModel"];
        if (string.IsNullOrWhiteSpace(modelo))
        {
            modelo = Environment.GetEnvironmentVariable("NVIDIA_MODEL");
        }
        _modelo = string.IsNullOrWhiteSpace(modelo) ? ModeloPorDefecto : modelo;

        if (!string.IsNullOrWhiteSpace(_apiKey))
        {
            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_apiKey}");
        }
        else
        {
            _logger.LogInformation("NvidiaApiKey no configurada. El servicio operará en modo heurístico de respaldo.");
        }

        _httpClient.BaseAddress = new Uri("https://integrate.api.nvidia.com/v1/");
    }

    public async Task<ClasificacionResult> ClasificarReporteAsync(string descripcion)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            return ClasificacionFallback(descripcion);
        }
        try
        {
            var prompt = ConstruirPrompt(descripcion);

            var request = new
            {
                model = _modelo,
                messages = new[]
                {
                    new { role = "system", content = "Eres el Agente Inteligente de Triage, Clasificación y Priorización de reportes de agua de ARJE. Responde EXCLUSIVAMENTE con JSON válido." },
                    new { role = "user", content = prompt }
                },
                temperature = 0.1,
                max_tokens = 250,
                top_p = 0.9
            };

            var response = await _httpClient.PostAsJsonAsync("chat/completions", request);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<NvidiaResponse>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            var content = result?.Choices?[0]?.Message?.Content?.Trim() ?? "";
            return ParsearRespuesta(content, descripcion);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error llamando a API NVIDIA, usando clasificación y priorización de respaldo (fallback)");
            return ClasificacionFallback(descripcion);
        }
    }

    // IDs, orden y títulos fijos por "Plantilla de Reporte de Indicadores — Atención Ciudadana ARJE" (docs/), secciones 4-9.
    private static readonly (string Id, string Titulo)[] SeccionesIndicadores = new[]
    {
        ("reportesPeriodo", "Reportes por periodo"),
        ("estadoGeneral", "Estado general de los reportes"),
        ("categorias", "Reportes por categoría"),
        ("cuadrillas", "Cuadrillas con más reportes atendidos"),
        ("motivosProceso", "Motivos de reportes en proceso"),
        ("motivosResolucion", "Motivos de resolución"),
    };

    public async Task<ReporteIndicadoresIADTO> GenerarReporteIndicadoresAsync(IndicadoresSnapshotRequestDTO snapshot)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            return GenerarReporteFallback(snapshot);
        }
        try
        {
            var request = new
            {
                model = _modelo,
                messages = new[]
                {
                    new { role = "system", content = "Eres un analista experto en operación de servicios de agua potable para ARJE (Atención Ciudadana). Recibirás datos ya calculados de un tablero de indicadores municipal y debes redactar, en español claro y profesional, el contenido de un reporte que sigue la \"Plantilla de Reporte de Indicadores — Atención Ciudadana ARJE\": resumen ejecutivo, explicación por sección y recomendaciones con acción, dato de respaldo y responsable. Responde EXCLUSIVAMENTE con un objeto JSON válido, sin texto antes ni después." },
                    new { role = "user", content = ConstruirPromptReporte(snapshot) }
                },
                temperature = 0.3,
                max_tokens = 1200,
                top_p = 0.9
            };

            var response = await _httpClient.PostAsJsonAsync("chat/completions", request);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<NvidiaResponse>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            var content = result?.Choices?[0]?.Message?.Content?.Trim() ?? "";

            return ParsearReporte(content, snapshot);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error llamando a API NVIDIA para reporte de indicadores, usando reporte de respaldo (fallback)");
            return GenerarReporteFallback(snapshot);
        }
    }

    private string ConstruirPromptReporte(IndicadoresSnapshotRequestDTO snapshot)
    {
        var datosJson = JsonSerializer.Serialize(snapshot);
        return $@"A continuación los datos del tablero de indicadores (periodo activo: ""{snapshot.Periodo}""):

{datosJson}

Redacta el reporte con base ÚNICAMENTE en estos datos (no inventes cifras), siguiendo la plantilla oficial de reportes de indicadores de ARJE. Responde ÚNICAMENTE un objeto JSON con esta estructura exacta:
{{
  ""resumenEjecutivo"": ""3 a 4 oraciones, en este orden: (1) efectividad del periodo, (2) completados frente a pendientes, (3) total recibido en el periodo y la categoría más recurrente, (4) acción prioritaria"",
  ""secciones"": [
    {{ ""id"": ""reportesPeriodo"", ""titulo"": ""Reportes por periodo"", ""explicacion"": ""..."" }},
    {{ ""id"": ""estadoGeneral"", ""titulo"": ""Estado general de los reportes"", ""explicacion"": ""..."" }},
    {{ ""id"": ""categorias"", ""titulo"": ""Reportes por categoría"", ""explicacion"": ""..."" }},
    {{ ""id"": ""cuadrillas"", ""titulo"": ""Cuadrillas con más reportes atendidos"", ""explicacion"": ""..."" }},
    {{ ""id"": ""motivosProceso"", ""titulo"": ""Motivos de reportes en proceso"", ""explicacion"": ""..."" }},
    {{ ""id"": ""motivosResolucion"", ""titulo"": ""Motivos de resolución"", ""explicacion"": ""..."" }}
  ],
  ""recomendaciones"": [""Acción concreta — respaldo: dato que la justifica · responsable: área sugerida"", ""... máximo 5, ordenadas por prioridad""]
}}
Incluye SIEMPRE las 6 secciones en ese orden y con esos ""id"" exactos, incluso si algún arreglo de datos viene vacío (en ese caso indícalo en la explicación). Cada recomendación debe seguir el formato ""Acción — respaldo: dato · responsable: área"".";
    }

    private ReporteIndicadoresIADTO ParsearReporte(string content, IndicadoresSnapshotRequestDTO snapshot)
    {
        try
        {
            var jsonStart = content.IndexOf('{');
            var jsonEnd = content.LastIndexOf('}');
            if (jsonStart >= 0 && jsonEnd > jsonStart)
            {
                var json = content.Substring(jsonStart, jsonEnd - jsonStart + 1);
                var parsed = JsonSerializer.Deserialize<ReporteJson>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (parsed != null && !string.IsNullOrWhiteSpace(parsed.ResumenEjecutivo))
                {
                    var fallback = GenerarReporteFallback(snapshot);
                    var seccionesPorId = (parsed.Secciones ?? new()).Where(s => !string.IsNullOrWhiteSpace(s.Id))
                        .ToDictionary(s => s.Id!, s => s, StringComparer.OrdinalIgnoreCase);

                    var secciones = SeccionesIndicadores.Select(s =>
                    {
                        if (seccionesPorId.TryGetValue(s.Id, out var encontrada) && !string.IsNullOrWhiteSpace(encontrada.Explicacion))
                        {
                            return new SeccionExplicacionDTO { Id = s.Id, Titulo = s.Titulo, Explicacion = encontrada.Explicacion!.Trim() };
                        }
                        return fallback.Secciones.First(f => f.Id == s.Id);
                    }).ToList();

                    return new ReporteIndicadoresIADTO
                    {
                        ResumenEjecutivo = parsed.ResumenEjecutivo.Trim(),
                        Secciones = secciones,
                        Recomendaciones = parsed.Recomendaciones is { Count: > 0 } ? parsed.Recomendaciones : fallback.Recomendaciones,
                        GeneradoConIA = true,
                        FechaGeneracion = DateTime.UtcNow,
                    };
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo deserializar respuesta de IA para reporte de indicadores: {Content}", content);
        }

        return GenerarReporteFallback(snapshot);
    }

    private ReporteIndicadoresIADTO GenerarReporteFallback(IndicadoresSnapshotRequestDTO snapshot)
    {
        var k = snapshot.Kpis;
        var total = k.ReportesHoy + k.EnProceso + k.Pendientes + k.Completados;

        string TopEtiqueta(List<EtiquetaTotalDTO> lista, string vacio) =>
            lista.Count == 0 ? vacio : lista.OrderByDescending(e => e.Total).First().Etiqueta;

        var explicaciones = new Dictionary<string, string>
        {
            ["reportesPeriodo"] = snapshot.ReportesPorPeriodo.Count < 2
                ? "No hay datos suficientes todavía para comparar la evolución en este periodo."
                : snapshot.ReportesPorPeriodo.Last().Recibidos >= snapshot.ReportesPorPeriodo.First().Recibidos
                    ? $"Los reportes recibidos aumentaron de {snapshot.ReportesPorPeriodo.First().Recibidos} a {snapshot.ReportesPorPeriodo.Last().Recibidos} a lo largo del periodo analizado."
                    : $"Los reportes recibidos disminuyeron de {snapshot.ReportesPorPeriodo.First().Recibidos} a {snapshot.ReportesPorPeriodo.Last().Recibidos} a lo largo del periodo analizado.",
            ["estadoGeneral"] = snapshot.EstadoGeneral.Count == 0
                ? "No hay datos suficientes todavía."
                : $"La mayoría de los reportes se encuentra en estado '{TopEtiqueta(snapshot.EstadoGeneral, "")}' con {snapshot.EstadoGeneral.OrderByDescending(e => e.Total).First().Total} casos.",
            ["categorias"] = snapshot.Categorias.Count == 0
                ? "No hay datos suficientes todavía."
                : $"La categoría de incidencia más frecuente es '{TopEtiqueta(snapshot.Categorias, "")}'.",
            ["cuadrillas"] = snapshot.Cuadrillas.Count == 0
                ? "No hay cuadrillas con reportes resueltos en este periodo."
                : $"La cuadrilla con mejor desempeño es '{snapshot.Cuadrillas.OrderByDescending(c => c.ReportesAtendidos).First().Nombre}'.",
            ["motivosProceso"] = snapshot.MotivosProceso.Count == 0
                ? "No hay datos históricos registrados todavía."
                : $"El motivo más común por el que los reportes permanecen en proceso es '{TopEtiqueta(snapshot.MotivosProceso, "")}'.",
            ["motivosResolucion"] = snapshot.MotivosResolucion.Count == 0
                ? "No hay datos históricos registrados todavía."
                : $"El motivo de resolución más común es '{TopEtiqueta(snapshot.MotivosResolucion, "")}'.",
        };

        var categoriaTop = TopEtiqueta(snapshot.Categorias, "sin categoría registrada");
        var cuadrillaTop = snapshot.Cuadrillas.Count == 0 ? null : snapshot.Cuadrillas.OrderByDescending(c => c.ReportesAtendidos).First();
        var motivoProcesoTop = TopEtiqueta(snapshot.MotivosProceso, "sin motivo registrado");

        // Orden fijado por la plantilla (sección 3): efectividad, completados vs pendientes, total+categoría, acción prioritaria.
        var resumen = $"La efectividad de atención ciudadana en el periodo es de {k.EfectividadPorcentaje}%, con {k.Completados} reportes completados frente a {k.Pendientes} pendientes. " +
            $"Se recibieron {total} reportes en el periodo, siendo '{categoriaTop}' la categoría más recurrente. " +
            (k.Pendientes > 0
                ? $"Se recomienda priorizar la atención de los {k.Pendientes} reportes pendientes."
                : "No hay reportes pendientes que requieran atención inmediata.");

        return new ReporteIndicadoresIADTO
        {
            ResumenEjecutivo = resumen,
            Secciones = SeccionesIndicadores.Select(s => new SeccionExplicacionDTO { Id = s.Id, Titulo = s.Titulo, Explicacion = explicaciones[s.Id] }).ToList(),
            Recomendaciones = new List<string>
            {
                $"Dar seguimiento prioritario a los reportes pendientes — respaldo: {k.Pendientes} pendientes · responsable: Atención Ciudadana",
                $"Revisar los reportes detenidos por '{motivoProcesoTop}' — respaldo: motivo más común en proceso · responsable: Supervisión de cuadrillas",
                $"Priorizar la atención de la categoría '{categoriaTop}' — respaldo: categoría más recurrente del periodo · responsable: Operación",
            }.Concat(cuadrillaTop is null ? Enumerable.Empty<string>() : new[]
            {
                $"Reforzar a la cuadrilla '{cuadrillaTop.Nombre}' con recursos o capacitación para replicar su desempeño — respaldo: {cuadrillaTop.ReportesAtendidos} reportes atendidos · responsable: Coordinación de cuadrillas",
            }).ToList(),
            GeneradoConIA = false,
            FechaGeneracion = DateTime.UtcNow,
        };
    }

    private string ConstruirPrompt(string descripcion)
    {
        var categoriasStr = string.Join(", ", Categorias);
        return $@"Eres el Agente Experto de Triage y Priorización de Incidencias de Agua Potable.
Analiza este reporte ciudadano: ""{descripcion}""

INSTRUCCIONES DE EVALUACIÓN:
1. Categoría: Asigna exactamente UNA de estas opciones: {categoriasStr}
2. Prioridad Operativa:
   - 'Critica' (score 0.85-1.00): Riesgo vital, socavón/hundimiento, fuga torrencial en vía principal, desabasto a hospitales/escuelas, inundación a viviendas o agua contaminada.
   - 'Alta' (score 0.65-0.84): Fuga de gran caudal en calle secundaria, desabasto total en colonia (>24h), registro sin tapa en banqueta concurrida.
   - 'Media' (score 0.35-0.64): Fuga domiciliaria externa moderada, baja presión generalizada, hidrante goteando, instalación rota sin riesgo de colapso.
   - 'Baja' (score 0.00-0.34): Goteo leve de medidor, medidor empañado sin fuga, aclaración administrativa, uso indebido menor.

Responde ÚNICAMENTE un objeto JSON válido con la siguiente estructura:
{{
  ""categoria"": ""nombre_exacto_categoria"",
  ""confianza"": 0.95,
  ""razonamiento"": ""breve justificación de categoría"",
  ""prioridad"": ""Critica"",
  ""scorePrioridad"": 0.92,
  ""justificacionPrioridad"": ""explicación clara y concisa del porqué de la prioridad asignada"",
  ""requiereAtencionInmediata"": true
}}";
    }

    private ClasificacionResult ParsearRespuesta(string content, string descripcionOriginal)
    {
        try
        {
            var jsonStart = content.IndexOf('{');
            var jsonEnd = content.LastIndexOf('}');
            if (jsonStart >= 0 && jsonEnd > jsonStart)
            {
                var json = content.Substring(jsonStart, jsonEnd - jsonStart + 1);
                var parsed = JsonSerializer.Deserialize<ClasificacionJson>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (parsed != null && !string.IsNullOrEmpty(parsed.Categoria))
                {
                    var catTrim = parsed.Categoria.Trim();
                    var tipoResuelto = ResolverTipoProblema(catTrim);

                    if (tipoResuelto is null)
                    {
                        _logger.LogWarning("La IA devolvió una categoría desconocida ({Categoria}); se usa la clasificación heurística.", catTrim);
                        return ClasificacionFallback(descripcionOriginal);
                    }

                    var tipoEnum = tipoResuelto.Value;

                    // Mapear prioridad
                    var prioridad = ParsearPrioridad(parsed.Prioridad);
                    var score = parsed.ScorePrioridad > 0 ? parsed.ScorePrioridad : ObtenerScorePorDefecto(prioridad);

                    return new ClasificacionResult
                    {
                        Categoria = catTrim,
                        TipoProblema = tipoEnum.ToString(),
                        Confianza = parsed.Confianza > 0 ? parsed.Confianza : 0.85,
                        Razonamiento = parsed.Razonamiento ?? "Clasificado por Agente IA",
                        Prioridad = prioridad,
                        ScorePrioridad = Math.Round(score, 2),
                        JustificacionPrioridad = !string.IsNullOrWhiteSpace(parsed.JustificacionPrioridad)
                            ? parsed.JustificacionPrioridad.Trim()
                            : $"Prioridad {prioridad} asignada según impacto y severidad evaluados por IA",
                        RequiereAtencionInmediata = parsed.RequiereAtencionInmediata || prioridad == PrioridadReporte.Critica
                    };
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo deserializar respuesta de IA: {Content}", content);
        }

        return ClasificacionFallback(descripcionOriginal);
    }

    private static TipoProblema? ResolverTipoProblema(string categoria)
    {
        var normalizada = Normalizar(categoria);

        foreach (var kvp in MapeoCategoriaAEnum)
        {
            if (Normalizar(kvp.Key) == normalizada)
            {
                return kvp.Value;
            }
        }

        if (normalizada.Length < 6)
        {
            return null;
        }

        string? mejorClave = null;
        foreach (var kvp in MapeoCategoriaAEnum)
        {
            var clave = Normalizar(kvp.Key);
            if (clave.Length >= 6 && (clave.Contains(normalizada) || normalizada.Contains(clave))
                && (mejorClave is null || clave.Length < mejorClave.Length))
            {
                mejorClave = kvp.Key;
            }
        }

        return mejorClave is null ? null : MapeoCategoriaAEnum[mejorClave];
    }

    private static string Normalizar(string valor)
    {
        var descompuesto = valor.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(descompuesto.Length);
        foreach (var caracter in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(caracter));
            }
        }
        return builder.ToString().Trim();
    }

    private PrioridadReporte ParsearPrioridad(string? prioridadStr)
    {
        if (string.IsNullOrWhiteSpace(prioridadStr)) return PrioridadReporte.Media;
        var p = prioridadStr.Trim().ToLowerInvariant();
        if (p.Contains("crit") || p.Contains("crít")) return PrioridadReporte.Critica;
        if (p.Contains("alt")) return PrioridadReporte.Alta;
        if (p.Contains("med")) return PrioridadReporte.Media;
        if (p.Contains("baj")) return PrioridadReporte.Baja;
        return PrioridadReporte.Media;
    }

    private double ObtenerScorePorDefecto(PrioridadReporte prioridad)
    {
        return prioridad switch
        {
            PrioridadReporte.Critica => 0.95,
            PrioridadReporte.Alta => 0.75,
            PrioridadReporte.Media => 0.50,
            PrioridadReporte.Baja => 0.25,
            _ => 0.50
        };
    }

    private ClasificacionResult ClasificacionFallback(string descripcion)
    {
        var desc = descripcion.ToLowerInvariant();

        // 1. Determinar categoría y tipo
        string categoria = "Otro";
        TipoProblema tipoProblema = TipoProblema.Otro;
        string razonamiento = "Clasificación por análisis heurístico de respaldo";
        double confianza = 0.75;

        if (desc.Contains("fuga") || desc.Contains("goteo") || desc.Contains("chorro") || desc.Contains("brote") || desc.Contains("escape"))
        {
            if (desc.Contains("domicil") || desc.Contains("casa") || desc.Contains("hogar"))
            {
                categoria = "Fuga domiciliaria";
                tipoProblema = TipoProblema.Fuga;
                razonamiento = "Detección de fuga en ámbito domiciliario";
            }
            else
            {
                categoria = "Fuga en vía pública";
                tipoProblema = TipoProblema.Fuga;
                razonamiento = "Detección de fuga de agua en vía pública";
            }
        }
        else if (desc.Contains("presion") || desc.Contains("presión") || desc.Contains("poco chorro") || desc.Contains("baja"))
        {
            categoria = "Baja presión del agua";
            tipoProblema = TipoProblema.FaltaAbastecimiento;
            razonamiento = "Detección de problemas de presión insuficiente";
        }
        else if (desc.Contains("no hay agua") || desc.Contains("sin agua") || desc.Contains("falta agua")
                 || desc.Contains("no tengo agua") || desc.Contains("no tengo servicio") || desc.Contains("sin servicio")
                 || desc.Contains("no hay servicio") || desc.Contains("no llega el agua") || desc.Contains("no nos llega")
                 || desc.Contains("se fue el agua") || desc.Contains("nos quitaron el agua") || desc.Contains("nos dejaron sin agua")
                 || desc.Contains("corte") || desc.Contains("suspension") || desc.Contains("suspensión"))
        {
            categoria = "Falta de abastecimiento";
            tipoProblema = TipoProblema.FaltaAbastecimiento;
            razonamiento = "Detección de desabasto total o corte de servicio";
        }
        else if (desc.Contains("intermitent") || desc.Contains("va y viene") || desc.Contains("a ratos"))
        {
            categoria = "Suministro intermitente";
            tipoProblema = TipoProblema.FaltaAbastecimiento;
            razonamiento = "Detección de suministro irregular";
        }
        else if (desc.Contains("hundim") || desc.Contains("socavon") || desc.Contains("socavón") || desc.Contains("hoyo") || desc.Contains("zanja"))
        {
            categoria = "Hundimiento o socavón por fuga";
            tipoProblema = TipoProblema.Fuga;
            razonamiento = "Detección de colapso de suelo o socavón por filtración de agua";
        }
        else if (desc.Contains("medidor") || desc.Contains("contador"))
        {
            categoria = "Medidor dañado";
            tipoProblema = TipoProblema.InstalacionRota;
            razonamiento = "Detección de daño en aparato de medición";
        }
        else if (desc.Contains("registro") || desc.Contains("tapa") || desc.Contains("alcantarilla"))
        {
            categoria = "Registro dañado o sin tapa";
            tipoProblema = TipoProblema.InstalacionRota;
            razonamiento = "Detección de registro o alcantarilla descubierta o dañada";
        }
        else if (desc.Contains("sucia") || desc.Contains("contaminada") || desc.Contains("turbia") || desc.Contains("mal olor") || desc.Contains("color"))
        {
            categoria = "Agua contaminada o sucia";
            tipoProblema = TipoProblema.Otro;
            razonamiento = "Detección de anomalías en calidad de agua potable";
        }
        else if (desc.Contains("roto") || desc.Contains("quebrado") || desc.Contains("dañado") || desc.Contains("grieta"))
        {
            categoria = "Instalación rota";
            tipoProblema = TipoProblema.InstalacionRota;
            razonamiento = "Detección de tubería o infraestructura hidráulica fracturada";
        }
        else if (desc.Contains("robo") || desc.Contains("ilegal") || desc.Contains("toma clandestina")
                 || desc.Contains("desperdicio") || desc.Contains("mal uso") || desc.Contains("haciendo mal uso")
                 || desc.Contains("conectarse") || desc.Contains("conexion") || desc.Contains("conexión")
                 || desc.Contains("se conecta") || desc.Contains("toma de agua"))
        {
            categoria = "Uso indebido";
            tipoProblema = TipoProblema.UsoIndebido;
            razonamiento = "Detección de presunto uso indebido o toma irregular";
        }

        // 2. Determinar Prioridad por análisis heurístico de severidad
        PrioridadReporte prioridad = PrioridadReporte.Media;
        double scorePrioridad = 0.50;
        string justificacionPrioridad;
        bool requiereInmediata = false;

        // Criterios de prioridad Crítica
        if (desc.Contains("socavon") || desc.Contains("socavón") || desc.Contains("hundim") ||
            desc.Contains("hospital") || desc.Contains("clinica") || desc.Contains("clínica") ||
            desc.Contains("escuela") || desc.Contains("inundaci") || desc.Contains("inundando") ||
            desc.Contains("peligro") || desc.Contains("vida") || desc.Contains("torrencial") ||
            desc.Contains("desesperad") || desc.Contains("cables") || desc.Contains("colaps") ||
            desc.Contains("caer") || desc.Contains("accidente"))
        {
            prioridad = PrioridadReporte.Critica;
            scorePrioridad = 0.95;
            justificacionPrioridad = "Prioridad Crítica: Se detectaron riesgos de colapso de suelo, afectación a centros vulnerables o peligro vial/estructural.";
            requiereInmediata = true;
        }
        // Criterios de prioridad Alta
        else if (desc.Contains("colonia") || desc.Contains("toda la") || desc.Contains("dias sin") ||
                 desc.Contains("días sin") || desc.Contains("muchos vecinos") || desc.Contains("sin servicio") ||
                 desc.Contains("avenida") || desc.Contains("calle principal") || desc.Contains("sin tapa") ||
                 desc.Contains("abierto") || desc.Contains("brote fuerte") || desc.Contains("caudal grande") ||
                 desc.Contains("mucha agua"))
        {
            prioridad = PrioridadReporte.Alta;
            scorePrioridad = 0.78;
            justificacionPrioridad = "Prioridad Alta: Fuga de gran volumen o desabasto generalizado que afecta a múltiples usuarios.";
        }
        // Criterios de prioridad Baja
        else if (desc.Contains("goteo leve") || desc.Contains("pequeña gota") || desc.Contains("empañado") ||
                 desc.Contains("empañado") || desc.Contains("vidrio sucio") || desc.Contains("aclaracion") ||
                 desc.Contains("aclaración") || desc.Contains("duda") || desc.Contains("poco a poco"))
        {
            prioridad = PrioridadReporte.Baja;
            scorePrioridad = 0.20;
            justificacionPrioridad = "Prioridad Baja: Reporte menor de baja urgencia sin riesgo a la red pública.";
        }
        // Criterio Media por defecto
        else
        {
            prioridad = PrioridadReporte.Media;
            scorePrioridad = 0.50;
            justificacionPrioridad = "Prioridad Media: Incidencia estándar programada para asignación de cuadrilla de zona.";
        }

        return new ClasificacionResult
        {
            Categoria = categoria,
            TipoProblema = tipoProblema.ToString(),
            Confianza = confianza,
            Razonamiento = razonamiento,
            Prioridad = prioridad,
            ScorePrioridad = scorePrioridad,
            JustificacionPrioridad = justificacionPrioridad,
            RequiereAtencionInmediata = requiereInmediata
        };
    }

    private class NvidiaResponse
    {
        public Choice[]? Choices { get; set; }
    }

    private class Choice
    {
        public Message? Message { get; set; }
    }

    private class Message
    {
        public string? Content { get; set; }
    }

    private class ClasificacionJson
    {
        public string? Categoria { get; set; }
        public double Confianza { get; set; }
        public string? Razonamiento { get; set; }
        public string? Prioridad { get; set; }
        public double ScorePrioridad { get; set; }
        public string? JustificacionPrioridad { get; set; }
        public bool RequiereAtencionInmediata { get; set; }
    }

    private class ReporteJson
    {
        public string? ResumenEjecutivo { get; set; }
        public List<SeccionJson>? Secciones { get; set; }
        public List<string>? Recomendaciones { get; set; }
    }

    private class SeccionJson
    {
        public string? Id { get; set; }
        public string? Titulo { get; set; }
        public string? Explicacion { get; set; }
    }
}