using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Infrastructure;
using Microsoft.Extensions.Logging;
using QS.DomainModel.UoW;
using Vodovoz.Core.Domain.Payments;
using Vodovoz.Core.Domain.Payments.PaymentsByToken;
using Vodovoz.Core.Domain.Repositories;
using Vodovoz.Core.Domain.Results;
using Vodovoz.Core.Domain.Sale;
using VodovozBusiness.Errors.Sale;

namespace Vodovoz.Core.Application.Sale
{
	public class OnlineOrderTemplateStatusHandler : IOnlineOrderTemplateStatusHandler
	{
		private readonly ILogger<OnlineOrderTemplateStatusHandler> _logger;
		private readonly IGenericRepository<OnlineOrderTemplateStatusChanged> _templateStatusChangedRepository;

		public OnlineOrderTemplateStatusHandler(
			ILogger<OnlineOrderTemplateStatusHandler> logger,
			IGenericRepository<OnlineOrderTemplateStatusChanged> templateStatusChangedRepository
			)
		{
			_logger = logger ?? throw new ArgumentNullException(nameof(logger));
			_templateStatusChangedRepository =
				templateStatusChangedRepository ?? throw new ArgumentNullException(nameof(templateStatusChangedRepository));
		}
		
		public async Task<Result> PauseTemplateAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			int? customerId,
			int? employeeId,
			CancellationToken cancellationToken
			)
		{
			if(template.Status == OnlineOrderTemplateStatus.Paused)
			{
				return Result.Success();
			}

			if(!template.CanPause)
			{
				var initiator = GetInitiatorString(customerId, employeeId);
				_logger.LogWarning("Попытка остановки шаблона {TemplateId} не в том статусе {TemplateStatus} инициатор {Initiator}",
					template.Id,
					template.Status.GetEnumDisplayName(),
					initiator
					);
				
				return Result.Failure(OnlineOrderTemplateApiErrors.OrderTemplatePauseUnavailable);
			}
			
			template.Status = OnlineOrderTemplateStatus.Paused;
			await uow.SaveAsync(template, cancellationToken: cancellationToken);

			await TryUpdateTemplateStatusChangedAsync(
				uow,
				template.Id,
				customerId,
				employeeId,
				OnlineOrderTemplateStatusChangedType.ToPause,
				cancellationToken
				);

			return Result.Success();
		}
		
		public Result<OnlineOrderTemplateStatusChanged> PauseTemplate(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			int? customerId,
			int? employeeId
		)
		{
			OnlineOrderTemplateStatusChanged statusChanged = null;
			
			if(template.Status == OnlineOrderTemplateStatus.Paused)
			{
				return Result.Success(statusChanged);
			}

			if(!template.CanPause)
			{
				var initiator = GetInitiatorString(customerId, employeeId);
				_logger.LogWarning("Попытка остановки шаблона {TemplateId} не в том статусе {TemplateStatus} инициатор {Initiator}",
					template.Id,
					template.Status.GetEnumDisplayName(),
					initiator
				);
				
				return Result.Failure<OnlineOrderTemplateStatusChanged>(OnlineOrderTemplateApiErrors.OrderTemplatePauseUnavailable);
			}
			
			template.Status = OnlineOrderTemplateStatus.Paused;
			
			statusChanged = TryUpdateTemplateStatusChanged(
				uow,
				template.Id,
				customerId,
				employeeId,
				OnlineOrderTemplateStatusChangedType.ToPause
			);

			return Result.Success(statusChanged);
		}

		public async Task<Result> ResumeTemplateAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			DateTime nextDeliveryDate,
			int? customerId,
			int? employeeId,
			CancellationToken cancellationToken
			)
		{
			if(template.Status == OnlineOrderTemplateStatus.Active)
			{
				return Result.Success();
			}

			if(!template.CanResume)
			{
				var initiator = GetInitiatorString(customerId, employeeId);
				_logger.LogWarning("Попытка возобновления шаблона {TemplateId} не в том статусе {TemplateStatus} инициатор {Initiator}",
					template.Id,
					template.Status.GetEnumDisplayName(),
					initiator
					);
				
				return Result.Failure(OnlineOrderTemplateApiErrors.OrderTemplateActionUnavailable);
			}
			
			template.Resume(nextDeliveryDate);
			await uow.SaveAsync(template.Schedule, cancellationToken: cancellationToken);
			await uow.SaveAsync(template, cancellationToken: cancellationToken);
			
			await TryUpdateTemplateStatusChangedAsync(
				uow,
				template.Id,
				customerId,
				employeeId,
				OnlineOrderTemplateStatusChangedType.ToResume,
				cancellationToken
				);

			return Result.Success();
		}
		
		public Result<OnlineOrderTemplateStatusChanged> ResumeTemplate(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			DateTime nextDeliveryDate,
			int? customerId,
			int? employeeId
		)
		{
			OnlineOrderTemplateStatusChanged statusChanged = null;
			
			if(template.Status == OnlineOrderTemplateStatus.Active)
			{
				return Result.Success(statusChanged);
			}

			if(!template.CanResume)
			{
				var initiator = GetInitiatorString(customerId, employeeId);
				_logger.LogWarning("Попытка возобновления шаблона {TemplateId} не в том статусе {TemplateStatus} инициатор {Initiator}",
					template.Id,
					template.Status.GetEnumDisplayName(),
					initiator
				);
				
				return Result.Failure<OnlineOrderTemplateStatusChanged>(OnlineOrderTemplateApiErrors.OrderTemplateActionUnavailable);
			}
			
			template.Resume(nextDeliveryDate);
			
			statusChanged = TryUpdateTemplateStatusChanged(
				uow,
				template.Id,
				customerId,
				employeeId,
				OnlineOrderTemplateStatusChangedType.ToResume
			);

			return Result.Success(statusChanged);
		}

		public async Task<Result> ArchiveTemplateAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			int? customerId,
			int? employeeId,
			CancellationToken cancellationToken
			)
		{
			if(template.Status == OnlineOrderTemplateStatus.Archived)
			{
				return Result.Success();
			}
			
			if(!OnlineOrderTemplate.CanArchiveStatuses.Contains(template.Status))
			{
				var initiator = GetInitiatorString(customerId, employeeId);
				_logger.LogWarning("Попытка архивации шаблона {TemplateId} не в том статусе {TemplateStatus} инициатор {Initiator}",
					template.Id,
					template.Status.GetEnumDisplayName(),
					initiator
				);
				
				return Result.Failure(OnlineOrderTemplateApiErrors.OrderTemplateArchiveUnavailable);
			}
			
			// Удаление сохранённого токена
			if(template.RecurrentPayment != null)
			{
				//TODO-6121 удалить его из сервиса, чтобы не было списаний
				var payment = uow.GetById<OnlinePaymentByToken>(template.RecurrentPayment.Id);
				
				if(payment != null)
				{
					await uow.DeleteAsync(payment, cancellationToken: cancellationToken);
				}
				
				template.RecurrentPayment = null;
			}
			
			template.Status = OnlineOrderTemplateStatus.Archived;
			await uow.SaveAsync(template, cancellationToken: cancellationToken);
			
			await TryUpdateTemplateStatusChangedAsync(
				uow,
				template.Id,
				customerId,
				employeeId,
				OnlineOrderTemplateStatusChangedType.ToArchive,
				cancellationToken);

			return Result.Success();
		}
		
		public Result<OnlineOrderTemplateStatusChanged> ArchiveTemplate(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			int? customerId,
			int? employeeId,
			int? archivingReasonId = null
		)
		{
			OnlineOrderTemplateStatusChanged statusChanged = null;
			
			if(template.Status == OnlineOrderTemplateStatus.Archived)
			{
				return Result.Success<OnlineOrderTemplateStatusChanged>(statusChanged);
			}
			
			if(!OnlineOrderTemplate.CanArchiveStatuses.Contains(template.Status))
			{
				var initiator = GetInitiatorString(customerId, employeeId);
				_logger.LogWarning("Попытка архивации шаблона {TemplateId} не в том статусе {TemplateStatus} инициатор {Initiator}",
					template.Id,
					template.Status.GetEnumDisplayName(),
					initiator
				);
				
				return Result.Failure<OnlineOrderTemplateStatusChanged>(OnlineOrderTemplateApiErrors.OrderTemplateArchiveUnavailable);
			}
			
			template.Status = OnlineOrderTemplateStatus.Archived;
			
			statusChanged = TryUpdateTemplateStatusChanged(
				uow,
				template.Id,
				customerId,
				employeeId,
				OnlineOrderTemplateStatusChangedType.ToArchive,
				archivingReasonId
				);

			return Result.Success<OnlineOrderTemplateStatusChanged>(statusChanged);
		}

		/// <summary>
		/// Перевод шаблона автозаказа в статус "Проблема с оплатой" (ТЗ 5904).
		/// </summary>
		public async Task<Result> MoveToPaymentProblemAsync(
			IUnitOfWork uow,
			OnlineOrderTemplate template,
			CancellationToken cancellationToken
			)
		{
			if(template.Status == OnlineOrderTemplateStatus.PaymentProblem)
			{
				return Result.Success();
			}
			
			// переводим активный шаблон или шаблон на паузе - на паузе стоящие автозаказы
			// тоже участвуют в автосписании (ТЗ 5904)
			if(template.Id <= 0
				|| (template.Status != OnlineOrderTemplateStatus.Active
					&& template.Status != OnlineOrderTemplateStatus.Paused))
			{
				_logger.LogWarning(
					"Попытка перевода шаблона {TemplateId} в PaymentProblem не из статуса {TemplateStatus}",
					template.Id,
					template.Status.GetEnumDisplayName()
				);

				return Result.Failure(OnlineOrderTemplateApiErrors.MoveToPaymentProblemUnavailable);
			}

			template.Status = OnlineOrderTemplateStatus.PaymentProblem;
			await uow.SaveAsync(template, cancellationToken: cancellationToken);

			_logger.LogInformation(
				"Шаблон автозаказа {TemplateId} переведен в PaymentProblem",
				template.Id);

			return Result.Success();
		}
		
		private string GetInitiatorString(int? customerId, int? employeeId) =>
			customerId.HasValue
				? $"клиент id {customerId.Value}"
				: employeeId.HasValue
					? $"сотрудник id {employeeId.Value}"
					: "неизвестный";
		
		private async Task<OnlineOrderTemplateStatusChanged> TryUpdateTemplateStatusChangedAsync(
			IUnitOfWork uow,
			int templateId,
			int? customerId,
			int? employeeId,
			OnlineOrderTemplateStatusChangedType statusChangedType,
			CancellationToken cancellationToken
		)
		{
			var changed = await GetStatusChangedEventAsync(uow, templateId, statusChangedType, cancellationToken);

			if(changed is null)
			{
				changed = OnlineOrderTemplateStatusChanged.Create(
					templateId, DateTime.Now, employeeId, customerId, statusChangedType
				);
			}
			else
			{
				changed.Update(customerId, employeeId, statusChangedType);
			}
			
			await uow.SaveAsync(changed, cancellationToken: cancellationToken);

			return changed;
		}
		
		private OnlineOrderTemplateStatusChanged TryUpdateTemplateStatusChanged(
			IUnitOfWork uow,
			int templateId,
			int? customerId,
			int? employeeId,
			OnlineOrderTemplateStatusChangedType statusChangedType,
			int? archivingReasonId = null
		)
		{
			var changed = GetStatusChangedEvent(uow, templateId, statusChangedType);

			if(changed is null)
			{
				changed = OnlineOrderTemplateStatusChanged.Create(
					templateId, DateTime.Now, employeeId, customerId, statusChangedType, archivingReasonId
				);
			}
			else
			{
				changed.Update(customerId, employeeId, statusChangedType, archivingReasonId);
			}
			
			return changed;
		}
		
		private async Task<OnlineOrderTemplateStatusChanged> GetStatusChangedEventAsync(
			IUnitOfWork uow,
			int templateId,
			OnlineOrderTemplateStatusChangedType statusChangedType,
			CancellationToken cancellationToken
		)
		{
			var changed = await _templateStatusChangedRepository.GetAsync(
					uow,
					x => x.TemplateId == templateId
						&& x.Type == statusChangedType,
					cancellationToken: cancellationToken)
				;
			
			return changed.Value.FirstOrDefault();
		}
		
		private OnlineOrderTemplateStatusChanged GetStatusChangedEvent(
			IUnitOfWork uow,
			int templateId,
			OnlineOrderTemplateStatusChangedType statusChangedType
		)
		{
			var changed = _templateStatusChangedRepository.Get(
					uow,
					x => x.TemplateId == templateId
						&& x.Type == statusChangedType
					);
			
			return changed.FirstOrDefault();
		}
	}
}
