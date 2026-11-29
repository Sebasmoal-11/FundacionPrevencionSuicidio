using FundacionPrevencion.DA;
using Microsoft.Extensions.DependencyInjection;

namespace FundacionPrevencion.BC.Configuracion
{
    public static class SolicitudServiceExtension
    {
        public static IServiceCollection AddSolicitudServices(
            this IServiceCollection services)
        {
            services.AddScoped<SolicitudDA>();
            services.AddScoped<SolicitudBC>();

            return services;
        }
    }
}