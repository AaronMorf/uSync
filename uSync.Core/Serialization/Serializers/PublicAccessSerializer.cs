using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Configuration;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Extensions;
using uSync.Core.Cache;
using uSync.Core.Mapping;
using uSync.Core.Models;

namespace uSync.Core.Serialization.Serializers;

[SyncSerializer("1FAC7264-6059-4C27-8DF2-94C18B054AEC", "Public Access Serializer", "protect")]
public class PublicAccessSerializer : SyncSerializerBase<PublicAccessEntry>, ISyncSerializer<PublicAccessEntry>, ISyncSerializerBase
{
    private readonly SyncValueMapperCollection syncMappers;
    private readonly IShortStringHelper shortStringHelper;
    private readonly IPublicAccessService publicAccessService;

    private readonly IContentService contentService;

    public PublicAccessSerializer(
        SyncValueMapperCollection syncMappers,
        IShortStringHelper shortStringHelper,
        IEntityService entityService,
        IPublicAccessService publicAccessService,
        IContentService contentService,
        ILogger<PublicAccessSerializer> logger)
        : base(entityService, logger)
    {
        this.syncMappers = syncMappers;
        this.shortStringHelper = shortStringHelper;
        this.publicAccessService = publicAccessService;
        this.contentService = contentService;
    }

    protected override SyncAttempt<XElement> SerializeCore(PublicAccessEntry item, SyncSerializerOptions options)
    {
        IContent nodeFromId = GetNodeFromId(item.ProtectedNodeId);
        XElement xElement = new XElement(base.ItemType, new XAttribute("Key", nodeFromId.Key), new XAttribute("Alias", nodeFromId.Name));
        XElement content = new XElement("Info", new XElement("Path", GetItemPath(nodeFromId.Id)), SerializeNode("LoginNode", item.LoginNodeId), SerializeNode("NoAccessNode", item.NoAccessNodeId));
        xElement.Add(content);
        xElement.Add(SerializeRules(item));
        return SyncAttempt<XElement>.SucceedIf(xElement != null, item.Key.ToString(), xElement, typeof(PublicAccessEntry), ChangeType.Export);
    }

    private XElement SerializeNode(string name, int id)
    {
        return new XElement(name, new XAttribute("Key", GetNodeKey(id)), GetItemPath(id));
    }

    private XElement SerializeRules(PublicAccessEntry item)
    {
        XElement xElement = new XElement("Rules");
        if (item.Rules != null && item.Rules.Any())
        {
            foreach (PublicAccessRule rule in item.Rules)
            {
                XElement content = new XElement("Rule", new XElement("RuleType", rule.RuleType), new XElement("RuleValue", rule.RuleValue));
                xElement.Add(content);
            }
        }

        return xElement;
    }

    private Guid GetNodeKey(int id)
    {
        if (id <= 0)
        {
            return Guid.Empty;
        }

        return contentService.GetById(id)?.Key ?? Guid.Empty;
    }

    public virtual string GetItemPath(IContent item) => GetFriendlyPath(item.Path);
    private string GetItemPath(int id)
    {
        return GetItemPath(contentService.GetById(id));
    }

    /// <summary>
    ///  Get the friendly path for an item, leaning on our internal cache
    ///  as best we can.
    /// </summary>
    /// <remarks>
    ///  The path is a list of ids, e.g -1,1024,1892,2094,4811
    ///  
    ///  for speed we cache path lookups so we don't have to do them again, 
    ///  (e.g -1,1024,1892) - 
    ///  
    ///  so when we get a path from a node, we want to find the largest 
    ///  string of ids that is cached, and then we will have to lookup 
    ///  the remainder, 
    ///  
    ///  we use to do this by recursing down, but entityService.GetAll is 
    ///  faster then individual calls to Get - so its quicker to do it
    ///  in a batch, as long as we don't ask for the ones we already know 
    ///  about. 
    /// </remarks>
    private string GetFriendlyPath(string path)
    {
        try
        {
            var ids = path.ToDelimitedList().Select(x => int.Parse(x, CultureInfo.InvariantCulture));
            var lookups = new List<int>();
            var friendlyPath = "";

            foreach (var id in ids.Where(x => x != -1))
            {
                var cachedItem = GetCachedName(id);
                if (cachedItem == null)
                {
                    lookups.Add(id);
                    friendlyPath += $"/[{id}]";
                }
                else
                {
                    friendlyPath += "/" + cachedItem.Name.ToSafeAlias(shortStringHelper);
                }
            }

            var items = syncMappers.EntityCache.GetAll(UmbracoObjectTypes.Document, lookups.ToArray());
            // var items = entityService.GetAll(this.umbracoObjectType, lookups.ToArray());
            foreach (var item in items)
            {
                AddToNameCache(item.Id, item.Key, item.Name);
                friendlyPath = friendlyPath.Replace($"[{item.Id}]", item.Name.ToSafeAlias(shortStringHelper));
            }

            return friendlyPath;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Unable to parse path {path}", path);
            return path;
        }
    }
    protected CachedName GetCachedName(int id)
                => syncMappers.EntityCache.GetName(id);

    protected void AddToNameCache(int id, Guid key, string name)
        => syncMappers.EntityCache.AddName(id, key, name);


    protected override SyncAttempt<PublicAccessEntry> DeserializeCore(XElement node, SyncSerializerOptions options)
    {
        XElement xElement = node.Element("Info");
        IContent nodeFromKey = GetNodeFromKey(xElement.Element("LoginNode"));
        IContent nodeFromKey2 = GetNodeFromKey(xElement.Element("NoAccessNode"));
        IContent content = GetNodeFromKey(node) ?? FindParentByPath(xElement.Element("Path").ValueOrDefault(string.Empty));
        if (content == null)
        {
            return SyncAttempt<PublicAccessEntry>.Fail(node.GetAlias(), null, ChangeType.ImportFail, "", new KeyNotFoundException("Cannot find content item"));
        }

		PublicAccessEntry publicAccessEntry = publicAccessService.GetEntryForContent(content);
        if (publicAccessEntry == null)
        {
            publicAccessEntry = new PublicAccessEntry(content, nodeFromKey, nodeFromKey2, new List<PublicAccessRule>());
            publicAccessService.Save(publicAccessEntry);
        }
        else
        {
            publicAccessEntry.LoginNodeId = nodeFromKey.Id;
            publicAccessEntry.NoAccessNodeId = nodeFromKey2.Id;
            publicAccessEntry.ProtectedNodeId = content.Id;
        }

        if (publicAccessEntry != null)
        {
            DeserializeRules(publicAccessEntry, node);
        }

        publicAccessService.Save(publicAccessEntry);
        return SyncAttempt<PublicAccessEntry>.Succeed(publicAccessEntry.Key.ToString(), publicAccessEntry, ChangeType.Import, "", saved: true, []);
    }

    protected IContent FindParentByPath(string path, bool failIfNotExact = false)
    {
        // logger.Debug(serializerType, "Looking for Parent by path {Path}", path);
        var folders = path.ToDelimitedList("/").ToList();
        return FindByPath(folders.Take(folders.Count - 1), failIfNotExact);
    }
    protected IContent FindByPath(IEnumerable<string> folders, bool failIfNotExact)
    {
        var item = default(IContent);
        foreach (var folder in folders)
        {
            logger.LogTrace("Looking for Item in folder {folder}", folder);
            var next = FindItem(folder, item);
            if (next == null)
            {
                // if we get lost 1/2 way we are returning that as the path? which would put us in an odd place?
                logger.LogTrace("Didn't find {folder} returning last found Parent", folder);

                // if we don't fail on exact this is OK, 
                // else its not - so we haven't 'found' the right place.
                return !failIfNotExact ? item : default;
            }

            item = next;
        }

        if (item == null)
        {
            logger.LogDebug("Parent not found in the path");
        }
        else
        {
            logger.LogTrace("Parent Item Found {Name} {id}", item.Name, item.Id);
        }

        return item;
    }
    protected virtual IContent FindItem(string alias, Guid parentKey)
    {
        var parentItem = contentService.GetById(parentKey);
        if (parentItem != null)
        {
            return FindItem(alias, parentItem);
        }
        else if (parentKey == Guid.Empty)
        {
            var rootNodes = contentService.GetRootContent();
            if (rootNodes.Any())
            {
                return rootNodes.FirstOrDefault(x => x.Name.ToSafeAlias(shortStringHelper).InvariantEquals(alias));
            }

            return default;
        }

        return default;
    }
    protected virtual IContent FindItem(string alias, IContent parent)
    {
        if (parent != null)
        {
            var children = entityService.GetChildren(parent.Id, UmbracoObjectTypes.Document);
            var child = children.FirstOrDefault(x => x.Name.ToSafeAlias(shortStringHelper).InvariantEquals(alias));
            if (child != null)
                return contentService.GetById(child.Id);
        }
        else
        {
            var rootNodes = contentService.GetRootContent();
            if (rootNodes.Any())
            {
                return rootNodes.FirstOrDefault(x => x.Name.ToSafeAlias(shortStringHelper).InvariantEquals(alias));
            }

            return default;
        }

        return default;
    }

    private IContent GetNodeFromKey(XElement node)
    {
        if (node == null)
        {
            return null;
        }

        Guid guid = node.Attribute("Key").ValueOrDefault(Guid.Empty);
        if (guid == Guid.Empty)
        {
            return null;
        }

        IContent byId = contentService.GetById(guid);
        if (byId != null)
        {
            return byId;
        }

        return null;
    }

    private IContent GetNodeFromId(int id)
    {
        return contentService.GetById(id);
    }

    private void DeserializeRules(PublicAccessEntry entry, XElement node)
    {
        List<PublicAccessRule> candidateRuleValues = new List<PublicAccessRule>();
        XElement xElement = node.Element("Rules");
        if (xElement != null && xElement.HasElements)
        {
            foreach (XElement item in xElement.Elements("Rule"))
            {
                string text = item.Element("RuleValue").ValueOrDefault(string.Empty);
                string text2 = item.Element("RuleType").ValueOrDefault(string.Empty);
                item.Element("Key").ValueOrDefault(Guid.Empty);
                if (!string.IsNullOrWhiteSpace(text) && !string.IsNullOrWhiteSpace(text2))
                {
                    candidateRuleValues.Add(new PublicAccessRule
                    {
                        RuleValue = text,
                        RuleType = text2
                    });
                }
            }
        }

        PublicAccessRule[] currentRules = entry.Rules.ToArray();
        IEnumerable<PublicAccessRule> enumerable = currentRules.Where((PublicAccessRule rule) => !candidateRuleValues.Any((PublicAccessRule x) => x.RuleType == rule.RuleType && x.RuleValue == rule.RuleValue));
        IEnumerable<PublicAccessRule> enumerable2 = candidateRuleValues.Where((PublicAccessRule rule) => !currentRules.Any((PublicAccessRule x) => x.RuleType == rule.RuleType && x.RuleValue == rule.RuleValue));
        foreach (PublicAccessRule item2 in enumerable)
        {
            entry.RemoveRule(item2);
        }

        foreach (PublicAccessRule item3 in enumerable2)
        {
            entry.AddRule(item3.RuleValue, item3.RuleType);
        }
    }

    public override SyncAttempt<XElement> SerializeEmpty(PublicAccessEntry item, SyncActionType change, string alias)
    {
        logger.LogDebug("Base: Serializing Empty Element {alias} {change}", alias, change);
        IContent nodeFromId = GetNodeFromId(item.ProtectedNodeId);
        XElement item2 = XElementExtensions.MakeEmpty(nodeFromId.Key, change, nodeFromId.Name);
        return SyncAttempt<XElement>.Succeed("Empty", item2, ChangeType.Removed, []);
    }

    public override void DeleteItem(PublicAccessEntry item)
    {
        publicAccessService.Delete(item);
    }

    public override PublicAccessEntry FindItem(Guid key)
    {
        IContent byId = contentService.GetById(key);
        if (byId != null)
        {
            return publicAccessService.GetEntryForContent(byId);
        }

        return null;
    }

    public override PublicAccessEntry FindItem(string alias)
    {
        return null;
    }

    public override string ItemAlias(PublicAccessEntry item)
    {
        return item.Key.ToString();
    }

    public override void SaveItem(PublicAccessEntry item)
    {
        publicAccessService.Save(item);
    }

    public override PublicAccessEntry FindItem(int id)
    {
        IContent byId = contentService.GetById(id);
        if (byId != null)
        {
            return publicAccessService.GetEntryForContent(byId);
        }

        return null;
    }
}