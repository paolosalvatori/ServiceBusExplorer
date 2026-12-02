using System;
using System.Reflection;
using Microsoft.Azure.NotificationHubs;
using Microsoft.Azure.NotificationHubs.Messaging;

namespace ServiceBusExplorer.NotificationHubs.Helpers
{
    public static class RegistrationTemplateEditor
    {
        public static string ReadBody(RegistrationDescription registration)
        {
            var property = EditableProperty(registration, "BodyTemplate", typeof(CDataMember));
            if (property == null)
            {
                throw new InvalidOperationException("The selected registration does not have an editable template body.");
            }
            return ((CDataMember)property.GetValue(registration))?.Value;
        }

        public static bool UpdateProperty(RegistrationDescription registration, string propertyName, object value)
        {
            Type propertyType;
            object propertyValue;
            if (propertyName == "BodyTemplate" && value is string body)
            {
                propertyType = typeof(CDataMember);
                propertyValue = new CDataMember(body);
            }
            else if (propertyName == "TemplateName" && (value == null || value is string))
            {
                propertyType = typeof(string);
                propertyValue = value;
            }
            else
            {
                return false;
            }

            var property = EditableProperty(registration, propertyName, propertyType);
            if (property == null) return false;
            property.SetValue(registration, propertyValue);
            return true;
        }

        private static PropertyInfo EditableProperty(RegistrationDescription registration, string name, Type type)
        {
            var property = registration?.GetType().GetProperty(name,
                BindingFlags.Instance | BindingFlags.Public, null, type, Type.EmptyTypes, null);
            return property?.GetSetMethod() == null ? null : property;
        }
    }
}
