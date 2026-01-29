using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

using uSync.Core.Models;

namespace uSync.Core.Serialization.Serializers
{
    /// <summary>
    ///  Serializer for MemberGroups and optionally the relations inside them.
    /// </summary>
    [SyncSerializer("19FA7E6D-3B88-44AA-AED4-94634C90A5B4", "MemberGroupSerializer", uSyncConstants.Serialization.MemberGroup)]
    public class MemberGroupSerializer
        : SyncSerializerBase<IMemberGroup>, ISyncSerializer<IMemberGroup>
    {
        private IMemberGroupService _memberGroupService;

        public MemberGroupSerializer(IEntityService entityService,
            IMemberGroupService memberGroupService,
            ILogger<MemberGroupSerializer> logger)
            : base(entityService, logger)
        {
            this._memberGroupService = memberGroupService;
        }

        protected override SyncAttempt<IMemberGroup> DeserializeCore(XElement node, SyncSerializerOptions options)
		{
			var item = FindItem(node);
			var key = node.GetKey();
            var alias = node.GetAlias();

            item ??= CreateRelation(key, alias);

            var details = new List<uSyncChange>();

            if (item.Key != key)
            {
                details.AddUpdate(uSyncConstants.Xml.Key, item.Key, key);
                item.Key = key;
            }

			this.SaveItem(item);

			return SyncAttempt<IMemberGroup>.Succeed(item.Name, item, ChangeType.Import, details);
        }

        /// <summary>
        ///  checks to see if this is a valid xml element for a MemberGroup
        /// </summary>
        public override bool IsValid(XElement node)
        {
            if (node?.GetAlias() == null) return false;
            return base.IsValid(node);
        }

        protected override SyncAttempt<XElement> SerializeCore(IMemberGroup item, SyncSerializerOptions options)
        {
            var node = this.InitializeBaseNode(item, item.Name);

            return SyncAttempt<XElement>.SucceedIf(
                node != null,
                item.Name,
                node,
                typeof(IMemberGroup),
                ChangeType.Export);
        }

        private MemberGroup CreateRelation(Guid key, string name)
        {
            return new MemberGroup()
            {
                Key = key,
                Name = name,
            };
        }

        // control methods.

        public override void DeleteItem(IMemberGroup item)
            => _memberGroupService.Delete(item);

        public override IMemberGroup FindItem(int id)
            => _memberGroupService.GetById(id);

        public override IMemberGroup FindItem(Guid key)
            => _memberGroupService.GetById(key);

        public override IMemberGroup FindItem(string alias)
            => _memberGroupService.GetByName(alias);

        public override string ItemAlias(IMemberGroup item)
            => item.Name;

        public override void SaveItem(IMemberGroup item)
            => _memberGroupService.Save(item);
    }
}