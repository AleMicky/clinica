using Clinica.Api.Modules.Almacenes.Existencia.Dtos;
using Riok.Mapperly.Abstractions;
using ExistenciaEntity = Clinica.Api.Modules.Almacenes.Existencia.Entity.Existencia;

namespace Clinica.Api.Modules.Almacenes.Existencia.Mappers;

[Mapper]
public static partial class ExistenciaMapper
{
    [MapperIgnoreSource(nameof(ExistenciaEntity.Almacen))]
    [MapperIgnoreSource(nameof(ExistenciaEntity.Producto))]
    [MapperIgnoreSource(nameof(ExistenciaEntity.ExistenciasPartidas))]
    public static partial ExistenciaResponse ToResponse(
        ExistenciaEntity entity);

    public static partial List<ExistenciaResponse> ToResponse(
        IEnumerable<ExistenciaEntity> entities);
}
