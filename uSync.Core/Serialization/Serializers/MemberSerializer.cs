using System;
using System.Collections.Generic;
using System.Xml.Linq;

using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core.Models;
using Umbraco.Extensions;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using uSync.Core.Mapping;

using uSync.Core.Models;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.Entities;
using System.Linq;

namespace uSync.Core.Serialization.Serializers
{
    [SyncSerializer("A1E4F2B8-3C11-4D2A-9F2B-1234567890AB", "MemberSerializer", uSyncConstants.Serialization.Members)]
    public class MemberSerializer : ContentSerializerBase<IMember>, ISyncSerializer<IMember>
    {
        private readonly IMemberService _memberService;

        public MemberSerializer(
            IEntityService entityService,
            ILocalizationService localizationService,
            IRelationService relationService,
            IShortStringHelper shortStringHelper,
            ILogger<MemberSerializer> logger,
            SyncValueMapperCollection syncMappers,
            IMemberService memberService)
            : base(entityService, localizationService, relationService, shortStringHelper, logger, UmbracoObjectTypes.Member, syncMappers)
        {
            this._memberService = memberService;
        }

        protected override SyncAttempt<IMember> DeserializeCore(XElement node, SyncSerializerOptions options)
        {
            var attempt = FindOrCreate(node);
            if (!attempt.Success) throw attempt.Exception;

            var details = new List<uSyncChange>();

            var item = attempt.Result;

            details.AddRange(DeserializeBase(item, node, options));

            var props = DeserializeProperties(item, node, options);
            details.AddRange(props.Result);

            // key handling
            var key = node.GetKey();
            if (key != Guid.Empty && item.Key != key)
            {
                details.AddUpdate(uSyncConstants.Xml.Key, item.Key, key);
                item.Key = key;
            }

            // email handling
            var email = node.GetEmail();
            if (!string.IsNullOrEmpty(email) && item.Email != email)
            {
                details.AddUpdate(uSyncConstants.Xml.Email, item.Email, email);
                item.Email = email;
            }

            // username handling
            var username = node.GetUsername();
            if (!string.IsNullOrEmpty(username) && item.Username != username)
            {
                details.AddUpdate(uSyncConstants.Xml.Username, item.Username, username);
                item.Username = username;
            }

            // raw password handling
            var rawPassword = node.GetRawPassword();
            if (!string.IsNullOrEmpty(rawPassword) && item.RawPasswordValue != rawPassword)
            {
                details.AddUpdate(uSyncConstants.Xml.RawPassword, item.RawPasswordValue, rawPassword);
                item.RawPasswordValue = rawPassword;
            }

            // approve handling
            var isApproved = node.GetUmbracoMemberApproved();
            if (item.IsApproved != isApproved)
            {
                details.AddUpdate(uSyncConstants.Xml.Approved, item.IsApproved, isApproved);
                item.IsApproved = isApproved;
            }

            SaveItem(item);

            var groups = node.Element("Groups")?.Elements("Group").Select(g => g.Value).Where(g => !string.IsNullOrEmpty(g)).ToList();
            if (groups != null)
            {
                var currentGroups = _memberService.GetAllRoles(item.Id);
                var groupsToAdd = groups.Except(currentGroups).ToList();
                var groupsToRemove = currentGroups.Except(groups).ToList();

                foreach (var group in groupsToAdd)
                {
                    details.AddUpdate("Group", null, group, $"Groups/{group}");
                    _memberService.AssignRole(item.Id, group);
                }

                foreach (var group in groupsToRemove)
                {
                    details.AddUpdate("Group", group, null, $"Groups/{group}");
                    _memberService.DissociateRole(item.Id, group);
                }
            }

            return SyncAttempt<IMember>.Succeed(item.Name, item, ChangeType.Import, details);
        }

        public override bool IsValid(XElement node)
        {
            if (node == null) return false;

            // var local = node.Name.LocalName ?? string.Empty;
            // if (!local.EndsWith("Member", StringComparison.InvariantCultureIgnoreCase) && local != uSyncConstants.Serialization.Members)
            //     return false;

            if (node.GetAlias() == null) return false;

            return true;
        }

        protected override SyncAttempt<XElement> SerializeCore(IMember item, SyncSerializerOptions options)
        {
            var node = InitializeNode(item, item.ContentTypeAlias ?? item.Name, options);

            var info = SerializeInfo(item, options);

            // member specific info
            info.Add(new XElement("Email", item.Email ?? string.Empty));
            info.Add(new XElement("Username", item.Username ?? string.Empty));
            info.Add(new XElement("MemberType", item.ContentTypeAlias ?? string.Empty));
            info.Add(new XElement("RawPassword", item.RawPasswordValue ?? string.Empty));
            info.Add(new XElement("PasswordQuestion", string.Empty));
            info.Add(new XElement("RawPasswordAnswer", string.Empty));

            var properties = SerializeProperties(item, options);

            node.Add(info);
            node.Add(properties);

            return SyncAttempt<XElement>.SucceedIf(
                node != null,
                item.Name,
                node,
                typeof(IMember),
                ChangeType.Export);
        }

        public override void DeleteItem(IMember item)
            => _memberService.Delete(item);

        public override IMember FindItem(int id)
            => _memberService.GetById(id);

        public override IMember FindItem(Guid key)
            => _memberService.GetByKey(key);

        public override IMember FindItem(string alias)
        {
            // try common lookups: username then email
            try
            {
                var byName = _memberService.GetByUsername(alias);
                if (byName != null) return byName;
            }
            catch { }

            try
            {
                var byEmail = _memberService.GetByEmail(alias);
                if (byEmail != null) return byEmail;
            }
            catch { }

            return null;
        }

        protected override Attempt<IMember> CreateItem(string alias, ITreeEntity parent, string itemType)
        {
            var item = _memberService.CreateMember(alias, alias, alias, itemType);
            if (item == null)
                return Attempt.Fail(item, new ArgumentException($"Unable to create member item of type {itemType}"));

            return Attempt.Succeed(item);
        }

        protected override IMember FindAtRoot(string alias)
        {
            // Members are not hierarchical - just try the common lookups
            return FindItem(alias);
        }

        public override string ItemAlias(IMember item)
            => item.Username ?? item.Name;

        public override void SaveItem(IMember item)
            => _memberService.Save(item);
    }
}
