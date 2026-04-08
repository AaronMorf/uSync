using Microsoft.Extensions.Logging;

using System;
using System.Collections.Generic;
using System.Linq;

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

namespace uSync.BackOffice.SyncHandlers.Handlers
{
    /// <summary>
    ///  Handler to manage Public Access entries via uSync 
    /// </summary>
    [SyncHandler("publicAccessHandler", "PublicAccess", "PublicAccess", 1048, Icon = "icon-lock usync-addon-icon", IsTwoPass = false, EntityType = "protect")]
    public class PublicAccessHandler : SyncHandlerBase<PublicAccessEntry, IPublicAccessService>, ISyncHandler,
        INotificationHandler<SavedNotification<PublicAccessEntry>>,
        INotificationHandler<DeletedNotification<PublicAccessEntry>>,
        INotificationHandler<SavingNotification<PublicAccessEntry>>,
        INotificationHandler<DeletingNotification<PublicAccessEntry>>
    {
        private readonly IPublicAccessService publicAccessService;

        private readonly IContentService contentService;

        public PublicAccessHandler(
            IPublicAccessService publicAccessService,
            IContentService contentService,
            ILogger<SyncHandlerBase<PublicAccessEntry, IPublicAccessService>> logger,
            IEntityService entityService,
            AppCaches appCaches,
            IShortStringHelper shortStringHelper,
            SyncFileService syncFileService,
            uSyncEventService mutexService,
            uSyncConfigService uSyncConfig,
            ISyncItemFactory syncItemFactory) : base(logger, entityService, appCaches, shortStringHelper, syncFileService, mutexService, uSyncConfig, syncItemFactory)
        {
            this.publicAccessService = publicAccessService;
            this.contentService = contentService;
        }

        public override string Group => "Members";

        public override IEnumerable<uSyncAction> ExportAll(string folder, HandlerSettings config, SyncUpdateCallback callback)
        {
            IEnumerable<PublicAccessEntry> all = publicAccessService.GetAll();
            List<uSyncAction> list = new List<uSyncAction>();
            foreach (PublicAccessEntry item in all)
            {
                list.AddRange(Export(item, folder, config));
            }

            return list;
        }

        protected override void DeleteViaService(PublicAccessEntry item)
        {
            publicAccessService.Delete(item);
        }

        protected override PublicAccessEntry GetFromService(int id)
        {
            return publicAccessService.GetAll().FirstOrDefault((PublicAccessEntry x) => x.Id == id);
        }

        protected override PublicAccessEntry GetFromService(Guid key)
        {
            IContent byId = contentService.GetById(key);
            if (byId != null)
            {
                return publicAccessService.GetEntryForContent(byId);
            }

            return null;
        }

        protected override PublicAccessEntry GetFromService(string alias)
        {
            return null;
        }

        // public override Guid GetItemKey(PublicAccessEntry item)
        // {
        //     return contentService.GetById(item.ProtectedNodeId)?.Key ?? Guid.Empty;
        // }

        protected override string GetItemName(PublicAccessEntry item)
        {
            IContent byId = contentService.GetById(item.ProtectedNodeId);
            if (byId == null)
            {
                return string.Empty;
            }

            return byId.Name;
        }

        protected override string GetItemPath(PublicAccessEntry item, bool useGuid, bool isFlat)
        {
            IContent byId = contentService.GetById(item.ProtectedNodeId);
            if (!useGuid)
            {
                return byId.Name;
            }

            return byId.Key.ToString();
        }

        protected override IEnumerable<IEntity> GetChildItems(int parent)
        {
            if (parent == -1)
            {
                return (from x in publicAccessService.GetAll()
                        where x != null
                        select x).Select((Func<PublicAccessEntry, IEntity>)((PublicAccessEntry x) => x));
            }

            return base.GetChildItems(parent);
        }
    }
}
