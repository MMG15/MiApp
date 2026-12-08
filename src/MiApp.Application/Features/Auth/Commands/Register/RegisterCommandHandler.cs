using MediatR;
using MiApp.Application.Contracts.Infrastructure;
using MiApp.Domain.Entities;
using MiApp.Domain.Enums;
using MiApp.Domain.Exceptions;
using MiApp.Domain.Interfaces;
using MiApp.Domain.ValueObjects;

namespace MiApp.Application.Features.Auth.Commands.Register;

public class RegisterCommandHandler : IRequestHandler<RegisterCommand, RegisterResponse>
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IPasswordHasher _passwordHasher;

    public RegisterCommandHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IJwtTokenService jwtTokenService,
        IPasswordHasher passwordHasher)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _jwtTokenService = jwtTokenService;
        _passwordHasher = passwordHasher;
    }

    public async Task<RegisterResponse> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        // Normaliza el email y verifica que no exista
        var email = Email.Create(request.Email);

        if (await _userRepository.ExistsAsync(email, cancellationToken))
            throw new DomainException($"Ya existe un usuario con el email '{email.Value}'.");

        var passwordHash = _passwordHasher.Hash(request.Password);

        // Los usuarios nuevos se registran como Customer
        // (los Admin se crean por seed o por cambio de rol).
        var user = User.Create(request.Name, email, passwordHash, UserRole.Customer);

        await _userRepository.AddAsync(user, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var token = _jwtTokenService.GenerateToken(user);

        return new RegisterResponse(user.Id, user.Name, user.Email.Value, user.Role.ToString(), token);
    }
}
