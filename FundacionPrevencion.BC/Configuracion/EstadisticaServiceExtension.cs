using FundacionPrevencion.DA;
using Microsoft.Extensions.DependencyInjection;

namespace FundacionPrevencion.BC.Configuracion
{
    public static class EstadisticaServiceExtension
    {
        public static IServiceCollection AddEstadisticaServices(
            this IServiceCollection services)
        {
            services.AddScoped<EstadisticaDA>();
            services.AddScoped<EstadisticaBC>();
            return services;
        }
    }
}
