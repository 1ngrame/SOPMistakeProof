using System;
using System.ComponentModel;
using System.Linq;

namespace SOPMistakeProofing.DAL
{
    [AttributeUsage(AttributeTargets.Property)]
    public class PropertyOrderAttribute : Attribute
    {
        public int Order { get; }
        public PropertyOrderAttribute(int order) { Order = order; }
    }

    [AttributeUsage(AttributeTargets.Class)]
    public class CategoryOrderAttribute : Attribute
    {
        public string[] Categories { get; }
        public CategoryOrderAttribute(params string[] categories) { Categories = categories; }
    }

    public class OrderedTypeDescriptionProvider : TypeDescriptionProvider
    {
        public OrderedTypeDescriptionProvider() : this(TypeDescriptor.GetProvider(typeof(object))) { }
        public OrderedTypeDescriptionProvider(TypeDescriptionProvider parent) : base(parent) { }

        public override ICustomTypeDescriptor GetTypeDescriptor(Type objectType, object instance)
        {
            var baseDescriptor = base.GetTypeDescriptor(objectType, instance);
            return new OrderedCustomTypeDescriptor(baseDescriptor, objectType);
        }
    }

    internal class OrderedCustomTypeDescriptor : CustomTypeDescriptor
    {
        private readonly Type _objectType;
        public OrderedCustomTypeDescriptor(ICustomTypeDescriptor parent, Type objectType) : base(parent)
        {
            _objectType = objectType;
        }

        public override PropertyDescriptorCollection GetProperties(Attribute[] attributes)
        {
            var props = base.GetProperties(attributes).Cast<PropertyDescriptor>();

            // 获取类别顺序，如果没有则为空
            var catOrderAttr = _objectType.GetCustomAttributes(typeof(CategoryOrderAttribute), true)
                .Cast<CategoryOrderAttribute>().FirstOrDefault();
            string[] catOrder = catOrderAttr?.Categories;

            // 为每个属性计算排序键：类别索引（若类别在列表中则使用索引，否则 int.MaxValue），然后属性顺序，再按名称
            var ordered = props.OrderBy(p =>
            {
                int catIndex = int.MaxValue;
                if (catOrder != null)
                {
                    var idx = Array.IndexOf(catOrder, p.Category);
                    if (idx >= 0) catIndex = idx;
                }
                // 如果没有 CategoryOrderAttribute，则保持 int.MaxValue，后续按 Category 的字母排序不会发生——
                // 我们使用 NoSort 在 PropertyGrid 中按此顺序显示。
                var propOrderAttr = p.Attributes[typeof(PropertyOrderAttribute)] as PropertyOrderAttribute;
                int propOrder = propOrderAttr?.Order ?? int.MaxValue;
                return (catIndex, propOrder, p.Category, p.Name);
            }).ToArray();

            return new PropertyDescriptorCollection(ordered, true);
        }

        public override PropertyDescriptorCollection GetProperties()
        {
            return GetProperties(new Attribute[0]);
        }
    }
}