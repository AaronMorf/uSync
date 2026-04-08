using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Extensions;

using uSync.BackOffice.Configuration;
using uSync.BackOffice.Services;
using uSync.Core;

using static Umbraco.Cms.Core.Constants;

namespace uSync.BackOffice.SyncHandlers.Handlers
{
	/// <summary>
	///  Handler to mange Member groups in uSync
	/// </summary>
	[SyncHandler(uSyncConstants.Handlers.MemberGroupHandler, "Member Groups", "MemberGroups", uSyncConstants.Priorites.MemberGroups,
		IsTwoPass = true, Icon = "icon-users", EntityType = UdiEntityType.MemberGroup)]
	public class MemberGroupHandler : SyncHandlerBase<IMemberGroup, IMemberGroupService>, ISyncHandler,
		INotificationHandler<SavedNotification<IMemberGroup>>,
		INotificationHandler<MovedNotification<IMemberGroup>>,
		INotificationHandler<DeletedNotification<IMemberGroup>>,
		INotificationHandler<SavingNotification<IMemberGroup>>,
		INotificationHandler<MovingNotification<IMemberGroup>>,
		INotificationHandler<DeletingNotification<IMemberGroup>>
	{
		private readonly IMemberGroupService memberGroupService;

		/// <inheritdoc/>
		public MemberGroupHandler(
			ILogger<MemberGroupHandler> logger,
			IEntityService entityService,
			IMemberGroupService memberGroupService,
			AppCaches appCaches,
			IShortStringHelper shortStringHelper,
			SyncFileService syncFileService,
			uSyncEventService mutexService,
			uSyncConfigService uSyncConfig,
			ISyncItemFactory syncItemFactory)
			: base(logger, entityService, appCaches, shortStringHelper, syncFileService, mutexService, uSyncConfig, syncItemFactory)
		{
			this.memberGroupService = memberGroupService;
		}
		public override string Group => "Members";

		/// <inheritdoc/>
		public override IEnumerable<uSyncAction> ExportAll(string folder, HandlerSettings config, SyncUpdateCallback callback)
		{
			var actions = new List<uSyncAction>();

			var items = memberGroupService.GetAll().ToList();

			foreach (var item in items.Select((memberGroup, index) => new { memberGroup, index }))
			{
				callback?.Invoke(item.memberGroup.Name, item.index, items.Count);
				actions.AddRange(Export(item.memberGroup, folder, config));
			}

			return actions;
		}

		/// <summary>
		///  Workout if we are excluding this memberGroup from export/import
		/// </summary>
		protected override bool ShouldExport(XElement node, HandlerSettings config)
		{
			var exclude = config.GetSetting<string>("Exclude", string.Empty);

			if (!string.IsNullOrWhiteSpace(exclude) && exclude.Contains(node.GetAlias()))
				return false;

			return true;
		}

		/// <inheritdoc/>
		protected override bool ShouldImport(XElement node, HandlerSettings config)
			=> ShouldExport(node, config);


		/// <inheritdoc/>
		protected override string GetItemName(IMemberGroup item)
			=> item.Name;

		/// <inheritdoc/>
		protected override string GetItemFileName(IMemberGroup item)
			=> GetItemAlias(item).ToSafeAlias(shortStringHelper);

		/// <inheritdoc/>
		protected override IEnumerable<IEntity> GetChildItems(int parent)
		{
			if (parent == -1)
				return memberGroupService.GetAll();

			return [];
		}
	}

}
