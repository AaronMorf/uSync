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
    ///  Handler to manage Members in uSync
    /// </summary>
    [SyncHandler(uSyncConstants.Handlers.MemberHandler, "Members", "Members", uSyncConstants.Priorites.Members,
        IsTwoPass = true, Icon = "icon-user", EntityType = UdiEntityType.Member)]
    public class MemberHandler : SyncHandlerBase<IMember, IMemberService>, ISyncHandler,
        INotificationHandler<SavedNotification<IMember>>,
        INotificationHandler<DeletedNotification<IMember>>,
        INotificationHandler<SavingNotification<IMember>>,
        INotificationHandler<DeletingNotification<IMember>>
    {
        private readonly IMemberService memberService;

        public MemberHandler(
            ILogger<MemberHandler> logger,
            IEntityService entityService,
            IMemberService memberService,
            AppCaches appCaches,
            IShortStringHelper shortStringHelper,
            SyncFileService syncFileService,
            uSyncEventService mutexService,
            uSyncConfigService uSyncConfig,
            ISyncItemFactory syncItemFactory)
            : base(logger, entityService, appCaches, shortStringHelper, syncFileService, mutexService, uSyncConfig, syncItemFactory)
        {
            this.memberService = memberService;
		}
		public override string Group => "Members";

		public override IEnumerable<uSyncAction> ExportAll(string folder, HandlerSettings config, SyncUpdateCallback callback)
        {
            var actions = new List<uSyncAction>();

            var entities = GetChildItems(-1).ToList();
            var items = entities.Select(e => GetFromService(e.Id)).Where(x => x != null).ToList();

            foreach (var item in items.Select((member, index) => new { member, index }))
            {
                callback?.Invoke(item.member.Name, item.index, items.Count);
                actions.AddRange(Export(item.member, folder, config));
            }

            return actions;
        }

        protected override bool ShouldExport(XElement node, HandlerSettings config)
        {
            var exclude = config.GetSetting<string>("Exclude", string.Empty);

            if (!string.IsNullOrWhiteSpace(exclude) && exclude.Contains(node.GetAlias()))
                return false;

            return true;
        }

        protected override bool ShouldImport(XElement node, HandlerSettings config)
            => ShouldExport(node, config);


        protected override string GetItemName(IMember item)
            => item.Name;

        protected override string GetItemFileName(IMember item)
            => GetItemAlias(item).ToSafeAlias(shortStringHelper);

        protected override IEnumerable<IEntity> GetChildItems(int parent)
        {
            if (parent == -1)
                return entityService.GetChildren(parent, this.itemObjectType);

            return System.Linq.Enumerable.Empty<IEntity>();
        }
    }
}
