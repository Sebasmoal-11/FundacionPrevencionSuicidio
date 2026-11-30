using FundacionPrevencion.DA;
using Microsoft.Extensions.DependencyInjection;

namespace FundacionPrevencion.BC.Configuracion
{
    public static class ModuloPersonalServiceExtension
    {
        public static IServiceCollection AddModuloPersonalServices(
            this IServiceCollection services)
        {
            services.AddScoped<FactorRiesgoDA>();
            services.AddScoped<FactorRiesgoBC>();
            services.AddScoped<SeguimientoDA>();
            services.AddScoped<SeguimientoBC>();
            return services;
        }
    }
}
