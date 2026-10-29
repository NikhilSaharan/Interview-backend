using InterviewBackend.Admin;
using InterviewBackend.Nijex;
using Mapster;

namespace InterviewBackend.Extensions;

/// <summary>
/// Mapster auto-mapping configurations for domain DTOs and models.
/// </summary>
public class AutoMappingExtensions : IRegister
{
    /// <summary>
    /// Registers TypeAdapter mapping rules.
    /// </summary>
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<DeviceRegisterDto, DeviceModel>();
        config.NewConfig<ChatFollowUpDto, NijexMessageModel>();
        config.NewConfig<DocumentUploadDto, NijexMessageModel>();
    }
}
