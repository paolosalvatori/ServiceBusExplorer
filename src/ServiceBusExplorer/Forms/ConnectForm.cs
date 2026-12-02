#region Copyright

//=======================================================================================
// Microsoft Azure Customer Advisory Team  
//
// This sample is supplemental to the technical guidance published on the community
// blog at http://www.appfabriccat.com/. 
// 
// Author: Paolo Salvatori
//=======================================================================================
// Copyright (c) Microsoft Corporation. All rights reserved.
// 
// LICENSED UNDER THE APACHE LICENSE, VERSION 2.0 (THE "LICENSE"); YOU MAY NOT USE THESE 
// FILES EXCEPT IN COMPLIANCE WITH THE LICENSE. YOU MAY OBTAIN A COPY OF THE LICENSE AT 
// http://www.apache.org/licenses/LICENSE-2.0
// UNLESS REQUIRED BY APPLICABLE LAW OR AGREED TO IN WRITING, SOFTWARE DISTRIBUTED UNDER THE 
// LICENSE IS DISTRIBUTED ON AN "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY 
// KIND, EITHER EXPRESS OR IMPLIED. SEE THE LICENSE FOR THE SPECIFIC LANGUAGE GOVERNING 
// PERMISSIONS AND LIMITATIONS UNDER THE LICENSE.
//=======================================================================================

#endregion

#region Using Directives

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ServiceBusExplorer.Helpers;
using ServiceBusExplorer.UIHelpers.Theming;
using Microsoft.ServiceBus;
using Microsoft.ServiceBus.Messaging;
using ServiceBusExplorer.Common.Entities;
using ServiceBusExplorer.Common.Helpers;

#endregion

// ReSharper disable once CheckNamespace

namespace ServiceBusExplorer.Forms
{
    public partial class ConnectForm : ThemedForm
    {
        #region Private Constants

        //***************************
        // Constants
        //***************************
        private const string SelectServiceBusNamespace = "Select a service bus namespace...";
        private const string EnterConnectionString = "Enter connection string...";
        private const string ExceptionFormat = "Exception: {0}";
        private const string InnerExceptionFormat = "InnerException: {0}";
        private const string UriLabel = "URI or Server FQDN:";
        private const string ConnectionStringLabel = "Connection String:";
        private const string QueueEntity = "Queue";
        private const string TopicEntity = "Topic";
        private const string SubscriptionEntity = "Subscription";
        private const string ConnectionStringTransportType = "transporttype";
        private const string ConnectionStringRuntimePort = "runtimeport";
        private const string DefaultNetMessagingRuntimePort = "9354";
        private const string DefaultAmqpRuntimePort = "5671";
        private const string AuthenticationModeLabel = "Authentication:";
        private const string SharedAccessKeyNameLabel = "Shared Access Key Name:";
        private const string SharedAccessKeyLabel = "Shared Access Key:";
        private const string TenantIdLabel = "Tenant ID (optional, but required for non-organizational accounts):";
        private const string SharedAccessSignatureAuthMode = "Shared Access Signature (SAS)";
        private const string EntraAuthMode = "Entra";
        private const string replacementText = "{replace}";
        private const string SelectedEntitiesTooltip = "Select which entity groups Service Bus Explorer loads for this namespace.";
        private const string EntraSelectedEntitiesTooltip =
            "Entra connections currently load queues and topics (subscription nodes remain available under topics), "
            + "plus Event Hubs when the namespace is detected as an Event Hubs namespace.";

        //***************************
        // Tooltips
        //***************************
        private const string ConnectionStringTooltip =
            "Microsoft Azure Service Bus\r\n"
            + "-----------------------------\r\n"
            + "Endpoint=sb://<servicebusnamespace>.servicebus.windows.net/;SharedAccessKeyName=<SAS policy name>;SharedAccessKey=<SAS policy key>\r\n"
            + "\r\n"
            + "Service Bus for Windows Server\r\n"
            + "---------------------------------\r\n"
            + "Endpoint=sb://<machinename>/<servicebusnamespace>;StsEndpoint=https://<machinename>:9355/<servicebusnamespace>;\r\n"
            + "RuntimePort=9354;ManagementPort=9355;WindowsUsername=<username>;WindowsDomain=<domain/machinename>;WindowsPassword=<password>";

        private const string UriTooltip = "Gets or sets the URI of the service bus namespace endpoint.";
        private const string AuthenticationModeTooltip = "Select how Service Bus Explorer authenticates to the namespace.";

        //***************************
        // Messages
        //***************************
        private const string ConnectionStringCannotBeNull = "The connection string cannot be null.";
        private const string InvalidEndpointMessage = "The format of the Service Bus endpoint is invalid.";

        #endregion

        #region Private Instance Fields

        private readonly ServiceBusHelper serviceBusHelper;
        private readonly ConfigFileUse configFileUse;
        private bool ignoreSelectedIndexChange;
        private bool updatingTransportSelection;
        private bool ignoreAuthModeChange;
        private bool settingService;
        private bool emulatorSelected;

        #endregion

        #region Private Static Fields

        private static int connectionStringIndex = -1;
        private static string connectionString;

        #endregion

        #region Public Constructor

        public ConnectForm(
            ServiceBusHelper serviceBusHelper,
            ConfigFileUse configFileUse,
            List<EntraTenantIdItem> entraTenantIds)
        {
            InitializeComponent();
            ThemeManager.SetHeaderBrandLogo(logoPictureBox);

            this.configFileUse = configFileUse;
            SetConfigFileUseLabelText(lblConfigFileUse);

            this.serviceBusHelper = serviceBusHelper;
            cboServiceBusNamespace.Items.Add(SelectServiceBusNamespace);
            cboServiceBusNamespace.Items.Add(EnterConnectionString);
            if (serviceBusHelper.ServiceBusNamespaces != null)
            {
                // ReSharper disable CoVariantArrayConversion
                cboServiceBusNamespace.Items.AddRange(serviceBusHelper.ServiceBusNamespaces.Keys.OrderBy(s => s).ToArray());
                // ReSharper restore CoVariantArrayConversion
            }

            ConnectivityMode = ServiceBusHelper.ConnectivityMode;
            cboConnectivityMode.DataSource = Enum.GetValues(typeof(ConnectivityMode));
            cboConnectivityMode.SelectedItem = ConnectivityMode;
            UseAmqpWebSockets = ServiceBusHelper.UseAmqpWebSockets;
            useAmqpWebSocketsCheckBox.Checked = UseAmqpWebSockets;

            cboAuthMode.Items.AddRange(new object[] { SharedAccessSignatureAuthMode, EntraAuthMode });
            cboAuthMode.SelectedIndex = 0;
            toolTip.SetToolTip(cboAuthMode, AuthenticationModeTooltip);

            cboTransportType.DataSource = Enum.GetValues(typeof(TransportType));
            var settings = new MessagingFactorySettings();
            SetTransportSelection(settings.TransportType);

            txtQueueFilterExpression.Text = FilterExpressionHelper.QueueFilterExpression;
            txtTopicFilterExpression.Text = FilterExpressionHelper.TopicFilterExpression;
            txtSubscriptionFilterExpression.Text = FilterExpressionHelper.SubscriptionFilterExpression;
            foreach (var item in ConfigurationHelper.Entities)
                cboSelectedEntities.Items.Add(item);

            cboServiceBusNamespace.SelectedIndex = connectionStringIndex > 0 && connectionStringIndex < cboServiceBusNamespace.Items.Count
                ? connectionStringIndex : 0;

            if (entraTenantIds != null)
            {
                cboTenantIds.Items.AddRange(entraTenantIds.Select(t => t.DisplayText).ToArray());
            }
        }

        void SetConfigFileUseLabelText(Label label)
        {
            var originalConfigFileUseInfo = label.Text;

            string replacement;

            switch (configFileUse)
            {
                case ConfigFileUse.ApplicationConfig:
                    replacement = "The application config file";
                    break;

                case ConfigFileUse.UserConfig:
                    replacement = "The user config file";
                    break;

                case ConfigFileUse.BothConfig:
                    replacement = "The application config file and the user config file";
                    break;

                default:
                    throw new InvalidOperationException($"Unexpected value, {configFileUse} in method " +
                        $"{nameof(SetConfigFileUseLabelText)}.");
            }

            var updatedConfigFileUseInfo = originalConfigFileUseInfo.Replace(replacementText, replacement);
            label.Text = updatedConfigFileUseInfo;
        }

        #endregion

        #region Public Properties

        public string Key { get; private set; }
        public string Uri { get; private set; }
        public string Namespace { get; private set; }
        public string SharedAccessKeyName { get; private set; }
        public string SharedAccessKey { get; private set; }
        public string ConnectionString { get; private set; }
        public string QueueFilterExpression { get; private set; }
        public string TopicFilterExpression { get; private set; }
        public string SubscriptionFilterExpression { get; private set; }
        public string EntityPath { get; private set; }
        public ConnectivityMode ConnectivityMode { get; private set; }
        public bool UseAmqpWebSockets { get; private set; }
        public TransportType TransportType { get; set; }

        /// <summary>
        /// When non-null, the caller should use this pre-built namespace instance
        /// (e.g. for AAD auth) instead of re-parsing ConnectionString.
        /// </summary>
        public ServiceBusNamespace ServiceBusNamespaceInstance { get; private set; }

        public List<string> SelectedEntities
        {
            get
            {
                if (SelectedAuthMode == ServiceBusAuthMode.Entra)
                {
                    // Include Event Hub entities — the actual namespace type is detected
                    // at connect time, and MainForm will load only what's available.
                    return new List<string>
                    {
                        Constants.QueueEntities,
                        Constants.TopicEntities,
                        Constants.EventHubEntities
                    };
                }

                return CurrentSelection?.Entities.ToList() ?? new List<string>();
            }
        }

        #endregion

        #region Event Handlers

        private RadioButton CreateServiceRadio(NamespaceService service, string label)
        {
            var radio = new RadioButton
            {
                Name = "radio" + service,
                Text = label,
                Tag = service,
                AutoSize = true,
                ForeColor = SystemColors.ControlText
            };
            radio.CheckedChanged += (sender, args) =>
            {
                if (!settingService && radio.Checked)
                {
                    UpdateSelectedEntitiesUi(false);
                    validation_TextChanged(sender, args);
                }
            };
            return radio;
        }

        private NamespaceService? SelectedService => (NamespaceService?)serviceChoices.Controls.OfType<RadioButton>()
            .FirstOrDefault(radio => radio.Checked)?.Tag;

        private NamespaceSelection CurrentSelection => SelectedService is NamespaceService service
            ? new NamespaceSelection(service, cboSelectedEntities.CheckBoxItems.Where(item => item.Checked).Select(item => item.Text))
            : null;

        private void SetService(NamespaceService? service)
        {
            settingService = true;
            try
            {
                foreach (var radio in serviceChoices.Controls.OfType<RadioButton>())
                    radio.Checked = (NamespaceService)radio.Tag == service;
            }
            finally { settingService = false; }
        }

        private void SetEmulatorChoices(bool emulator)
        {
            emulatorSelected = emulator;
            foreach (var radio in serviceChoices.Controls.OfType<RadioButton>())
            {
                var service = (NamespaceService)radio.Tag;
                radio.Enabled = !emulator || service == NamespaceService.ServiceBus || service == NamespaceService.Custom;
            }
        }

        internal void SelectProfile(string key, string rawConnection = null)
        {
            if (key != null)
                cboServiceBusNamespace.SelectedItem = key;
            else
            {
                cboServiceBusNamespace.SelectedIndex = 1;
                PopulateManualConnectionFields(rawConnection);
            }
        }

        internal ServiceBusNamespace ProfileToRemember
        {
            get
            {
                GetSelectionState(out var type, out var hasStsEndpoint, out var profile);
                return rememberNamespaceService.Checked && IsLegacySavedSasProfile(profile)
                    && SavedCredentialsAreUnchanged(profile, type, hasStsEndpoint) ? profile : null;
            }
        }

        private bool IsLegacySavedSasProfile(ServiceBusNamespace profile) =>
            SelectedAuthMode == ServiceBusAuthMode.Sas && profile != null && !profile.IsEntra &&
            profile.KnownSelection == null;

        private bool SavedCredentialsAreUnchanged(ServiceBusNamespace profile, ServiceBusNamespaceType type, bool hasStsEndpoint) =>
            UsesRawConnectionStringEditor(type, hasStsEndpoint)
                ? txtUri.Text == profile.ConnectionString
                : txtUri.Text == (profile.Uri ?? string.Empty) &&
                  txtEntityPath.Text == (profile.EntityPath ?? string.Empty) &&
                  txtIssuerName.Text == (profile.SharedAccessKeyName ?? string.Empty) &&
                  txtIssuerSecret.Text == (profile.SharedAccessKey ?? string.Empty);

        private void btnCancel_Click(object sender, EventArgs e)
        {
            Close();
        }

        private void btnOk_Click(object sender, EventArgs e)
        {
            if (!btnOk.Enabled) return;
            BuildCurrentConnectionString();
            if (string.IsNullOrWhiteSpace(ConnectionString))
            {
                MainForm.StaticWriteToLog(ConnectionStringCannotBeNull);
                return;
            }
            DialogResult = DialogResult.OK;
            ConnectivityMode = (ConnectivityMode)cboConnectivityMode.SelectedItem;
            UseAmqpWebSockets = useAmqpWebSocketsCheckBox.Checked;
            QueueFilterExpression = txtQueueFilterExpression.Text;
            TopicFilterExpression = txtTopicFilterExpression.Text;
            SubscriptionFilterExpression = txtSubscriptionFilterExpression.Text;
            connectionStringIndex = cboServiceBusNamespace.SelectedIndex;
            if (cboServiceBusNamespace.Text == EnterConnectionString)
            {
                connectionString = ConnectionString;
            }
        }

        internal bool TryConnectToNamespace(out ServiceBusNamespace candidate)
        {
            candidate = ServiceBusNamespaceInstance ?? ServiceBusNamespace.GetServiceBusNamespace(
                Key ?? "Manual", ConnectionString, MainForm.StaticWriteToLog);
            if (candidate == null || candidate.IsEntra != (SelectedAuthMode == ServiceBusAuthMode.Entra)) return false;
            if (!candidate.IsEntra)
            {
                candidate.Selection = CurrentSelection;
                if (candidate.Selection == null) return false;
            }
            var namespaceToConnect = candidate;
            return MainForm.ConnectAndPublishSettings(() => serviceBusHelper.Connect(namespaceToConnect),
                ConnectivityMode, UseAmqpWebSockets, QueueFilterExpression, TopicFilterExpression, SubscriptionFilterExpression);
        }

        private ServiceBusAuthMode SelectedAuthMode =>
            cboAuthMode.SelectedIndex == 1
                ? ServiceBusAuthMode.Entra
                : ServiceBusAuthMode.Sas;

        private void SetSelectedAuthMode(ServiceBusAuthMode authMode)
        {
            ignoreAuthModeChange = true;
            cboAuthMode.SelectedIndex = authMode == ServiceBusAuthMode.Entra ? 1 : 0;
            ignoreAuthModeChange = false;
        }

        private void GetSelectionState(out ServiceBusNamespaceType connectionStringType,
            out bool containsStsEndpoint,
            out ServiceBusNamespace selectedNamespace)
        {
            selectedNamespace = cboServiceBusNamespace.SelectedIndex > 1 &&
                                serviceBusHelper.ServiceBusNamespaces.ContainsKey(cboServiceBusNamespace.Text)
                ? serviceBusHelper.ServiceBusNamespaces[cboServiceBusNamespace.Text]
                : null;

            connectionStringType = selectedNamespace?.ConnectionStringType ?? ServiceBusNamespaceType.Custom;
            Key = selectedNamespace != null ? cboServiceBusNamespace.Text : null;
            containsStsEndpoint = !string.IsNullOrWhiteSpace(selectedNamespace?.StsEndpoint);
        }

        private bool UsesRawConnectionStringEditor(ServiceBusNamespaceType connectionStringType, bool containsStsEndpoint)
        {
            if (serviceBusHelper.ServiceBusNamespaces.TryGetValue(cboServiceBusNamespace.Text, out var saved) &&
                saved?.UseDevelopmentEmulator == true)
            {
                return SelectedAuthMode == ServiceBusAuthMode.Sas;
            }
            return connectionStringType == ServiceBusNamespaceType.OnPremises ||
                   containsStsEndpoint ||
                   (cboServiceBusNamespace.Text == EnterConnectionString &&
                    SelectedAuthMode == ServiceBusAuthMode.Sas);
        }

        private void UpdateConnectionSettingsUi(ServiceBusNamespaceType connectionStringType, bool containsStsEndpoint)
        {
            var usesRawConnectionStringEditor = UsesRawConnectionStringEditor(connectionStringType, containsStsEndpoint);
            var isEntra = !usesRawConnectionStringEditor && SelectedAuthMode == ServiceBusAuthMode.Entra;
            UpdateSelectedEntitiesUi(isEntra);

            lblNamespace.Text = AuthenticationModeLabel;

            lblUri.Text = usesRawConnectionStringEditor ? ConnectionStringLabel : UriLabel;
            txtUri.Multiline = usesRawConnectionStringEditor;
            txtUri.Size = usesRawConnectionStringEditor ? new Size(336, 44) : new Size(336, 20);
            toolTip.SetToolTip(txtUri, usesRawConnectionStringEditor ? ConnectionStringTooltip : UriTooltip);

            lblEntityPath.Visible = !usesRawConnectionStringEditor;
            txtEntityPath.Visible = !usesRawConnectionStringEditor;

            lblIssuerNameOrTenantId.Visible = !usesRawConnectionStringEditor;
            txtIssuerName.Visible = !usesRawConnectionStringEditor;
            txtIssuerName.Enabled = !usesRawConnectionStringEditor;

            lblIssuerSecret.Visible = !usesRawConnectionStringEditor && !isEntra;
            txtIssuerSecret.Visible = !usesRawConnectionStringEditor && !isEntra;
            txtIssuerSecret.Enabled = !usesRawConnectionStringEditor && !isEntra;

            if (usesRawConnectionStringEditor)
            {
                lblIssuerNameOrTenantId.Text = SharedAccessKeyNameLabel;
                cboTenantIds.Visible = false;
                return;
            }

            if (isEntra)
            {
                lblIssuerNameOrTenantId.Text = TenantIdLabel;
                txtIssuerName.Visible = false;
                cboTenantIds.Visible = true;
            }
            else
            {
                lblIssuerNameOrTenantId.Text = SharedAccessKeyNameLabel;
                txtIssuerName.Visible = true;
                cboTenantIds.Visible = false;
            }
        }

        private void UpdateSelectedEntitiesUi(bool isEntra)
        {
            serviceChoices.Visible = !isEntra;
            var custom = SelectedService == NamespaceService.Custom;
            var selection = CurrentSelection;
            cboSelectedEntities.Visible = isEntra || custom;
            lblSelectedEntities.Visible = isEntra || selection != null;
            lblSelectedEntities.Text = isEntra || custom ? "Selected Entities:" : string.Join(", ", selection?.Entities ?? Array.Empty<string>());
            var enableFilters = isEntra || custom || SelectedService == NamespaceService.ServiceBus;
            txtQueueFilterExpression.Enabled = btnOpenQueueFilterForm.Enabled = btnClearQueueFilterExpression.Enabled = enableFilters;
            txtTopicFilterExpression.Enabled = btnOpenTopicFilterForm.Enabled = btnClearTopicFilterExpression.Enabled = enableFilters;
            txtSubscriptionFilterExpression.Enabled = btnOpenSubscriptionFilterForm.Enabled = btnClearSubscriptionFilterExpression.Enabled = enableFilters;
            toolTip.SetToolTip(cboSelectedEntities, isEntra ? EntraSelectedEntitiesTooltip : SelectedEntitiesTooltip);
            cboSelectedEntities.Enabled = !isEntra;
            cboSelectedEntities._CheckBoxComboBoxListControl.SynchroniseControlsWithComboBoxItems();

            if (cboSelectedEntities.Items.Count > 0)
            {
                cboSelectedEntities.Items[0] = isEntra
                    ? $"{Constants.QueueEntities}, {Constants.TopicEntities} ({Constants.SubscriptionEntities}), {Constants.EventHubEntities}"
                    : cboSelectedEntities.GetCSVText(true);
            }
        }

        private void ClearConnectionFields()
        {
            txtUri.Text = string.Empty;
            txtEntityPath.Text = string.Empty;
            txtIssuerName.Text = string.Empty;
            cboTenantIds.SelectedIndex = -1;
            cboTenantIds.Text = string.Empty;
            txtIssuerSecret.Text = string.Empty;
        }

        private static Dictionary<string, string> ParseConnectionStringParts(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return new Dictionary<string, string>();
            }

            var trimmedValue = value.Trim();
            if (trimmedValue.IndexOf("=", StringComparison.Ordinal) < 0)
            {
                return new Dictionary<string, string>();
            }

            return trimmedValue
                .Split(';')
                .Where(p => p.IndexOf('=') > 0)
                .GroupBy(p => p.Substring(0, p.IndexOf('=')).Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key,
                    group => group.Last().Substring(group.Last().IndexOf('=') + 1).Trim(),
                    StringComparer.OrdinalIgnoreCase);
        }

        private static string ExtractEndpoint(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return value;
            }

            var trimmedValue = value.Trim();
            if (trimmedValue.IndexOf('=') < 0)
            {
                return trimmedValue;
            }

            var parameters = ParseConnectionStringParts(trimmedValue);
            return parameters.TryGetValue("endpoint", out var endpoint)
                ? endpoint
                : trimmedValue;
        }

        private static string ExtractEntityPath(string value)
        {
            var parameters = ParseConnectionStringParts(value);
            return parameters.TryGetValue("entitypath", out var entityPath)
                ? entityPath
                : null;
        }

        private ServiceBusNamespace BuildEntraNamespaceFromFields(string key)
        {
            var transportType = cboTransportType.SelectedItem is TransportType selectedTransportType
                ? selectedTransportType
                : new MessagingFactorySettings().TransportType;
            var entraConnectionString = ServiceBusNamespace.BuildEntraConnectionString(
                ExtractEndpoint(txtUri.Text),
                string.IsNullOrWhiteSpace(cboTenantIds.Text) ?
                    null : cboTenantIds.Text.Trim(),
                transportType,
                string.IsNullOrWhiteSpace(txtEntityPath.Text) ? null : txtEntityPath.Text.Trim());

            return ServiceBusNamespace.GetServiceBusNamespace(key, entraConnectionString, (message, asynchronous) => { });
        }

        private void PopulateManualConnectionFields(string savedConnectionString)
        {
            ClearConnectionFields();

            if (string.IsNullOrWhiteSpace(savedConnectionString))
            {
                SetSelectedAuthMode(ServiceBusAuthMode.Sas);
                GetSelectionState(out var emptyConnectionStringType, out var emptyContainsStsEndpoint, out _);
                UpdateConnectionSettingsUi(emptyConnectionStringType, emptyContainsStsEndpoint);
                return;
            }

            var savedNamespace = ServiceBusNamespace.GetServiceBusNamespace("Manual", savedConnectionString,
                (message, asynchronous) => { });

            if (savedNamespace?.IsEntra == true)
            {
                SetSelectedAuthMode(ServiceBusAuthMode.Entra);
                GetSelectionState(out var aadConnectionStringType, out var aadContainsStsEndpoint, out _);
                UpdateConnectionSettingsUi(aadConnectionStringType, aadContainsStsEndpoint);
                txtUri.Text = savedNamespace.Uri;
                cboTenantIds.Text = savedNamespace.TenantId;
                txtEntityPath.Text = savedNamespace.EntityPath;
                SetTransportSelection(savedNamespace.TransportType);
                return;
            }

            SetSelectedAuthMode(ServiceBusAuthMode.Sas);
            GetSelectionState(out var rawConnectionStringType, out var rawContainsStsEndpoint, out _);
            UpdateConnectionSettingsUi(rawConnectionStringType, rawContainsStsEndpoint);
            txtUri.Text = savedConnectionString;
        }

        private void BuildCurrentConnectionString()
        {
            ServiceBusNamespaceInstance = null;
            GetSelectionState(out var connectionStringType, out var containsStsEndpoint, out var saved);

            if (!UsesRawConnectionStringEditor(connectionStringType, containsStsEndpoint) &&
                SelectedAuthMode == ServiceBusAuthMode.Entra)
            {
                var entraNamespace = BuildEntraNamespaceFromFields(Key ?? "Manual");
                TransportType = cboTransportType.SelectedItem is TransportType selectedTransportType
                    ? selectedTransportType
                    : new MessagingFactorySettings().TransportType;

                ConnectionString = ServiceBusNamespace.BuildEntraConnectionString(
                    entraNamespace?.Uri ?? ExtractEndpoint(txtUri.Text),
                    string.IsNullOrWhiteSpace(cboTenantIds.Text) ? null : cboTenantIds.Text.Trim(),
                    TransportType,
                    string.IsNullOrWhiteSpace(txtEntityPath.Text) ? null : txtEntityPath.Text.Trim());

                ServiceBusNamespaceInstance = entraNamespace;
                Uri = entraNamespace?.Uri;
                Namespace = entraNamespace?.Namespace;
                EntityPath = entraNamespace?.EntityPath;
                TransportType = entraNamespace?.TransportType ?? TransportType;
                SharedAccessKeyName = null;
                SharedAccessKey = null;
                return;
            }

            if (UsesRawConnectionStringEditor(connectionStringType, containsStsEndpoint))
            {
                ConnectionString = txtUri.Text;
                Uri = null;
                Namespace = null;
                EntityPath = null;
                SharedAccessKeyName = null;
                SharedAccessKey = null;
                return;
            }

            Uri = ExtractEndpoint(txtUri.Text);
            TransportType = cboTransportType.SelectedItem is TransportType transportType
                ? transportType
                : new MessagingFactorySettings().TransportType;
            EntityPath = txtEntityPath.Text.Trim();
            SharedAccessKeyName = txtIssuerName.Text;
            SharedAccessKey = txtIssuerSecret.Text;

            if (saved?.IsEntra == false && !string.IsNullOrEmpty(saved.ConnectionString))
            {
                ConnectionString = saved.ConnectionString;
                // Only replace fields the user edited. The structured editor does not expose every SDK setting.
                void Update(string name, string original, string edited)
                {
                    if (string.Equals(original ?? "", edited ?? "", StringComparison.Ordinal)) return;
                    ConnectionString = ReplaceConnectionStringSetting(ConnectionString, name, edited, true);
                }
                Update("Endpoint", saved.Uri, Uri);
                Update("SharedAccessKeyName", saved.SharedAccessKeyName, SharedAccessKeyName);
                Update("SharedAccessKey", saved.SharedAccessKey, SharedAccessKey);
                Update("EntityPath", saved.EntityPath, string.IsNullOrEmpty(EntityPath) ? null : EntityPath);
                if (saved.TransportType != TransportType)
                    ConnectionString = ChangeTransport(ConnectionString, TransportType);
            }
            else if (string.IsNullOrEmpty(EntityPath))
            {
                ConnectionString = string.Format(ServiceBusNamespace.SasConnectionStringFormat,
                    Uri,
                    SharedAccessKeyName,
                    SharedAccessKey,
                    TransportType);
            }
            else
            {
                ConnectionString = string.Format(ServiceBusNamespace.SasConnectionStringEntityPathFormat,
                    Uri,
                    SharedAccessKeyName,
                    SharedAccessKey,
                    TransportType,
                    EntityPath);
            }

            var parsedNamespace = ServiceBusNamespace.GetServiceBusNamespace(Key ?? "Manual", ConnectionString,
                (message, asynchronous) => { });
            Namespace = parsedNamespace?.Namespace;
        }

        private void validation_TextChanged(object sender, EventArgs e)
        {
            GetSelectionState(out var connectionStringType, out var containsStsEndpoint, out var profile);
            var isLegacyProfile = IsLegacySavedSasProfile(profile);
            var canRemember = isLegacyProfile && SavedCredentialsAreUnchanged(profile, connectionStringType, containsStsEndpoint);
            rememberNamespaceService.Visible = canRemember;
            if (!canRemember) rememberNamespaceService.Checked = false;
            grouperFilters.GroupTitle = isLegacyProfile
                ? "Choose a service for this saved connection"
                : "Namespace service and filters";

            if (cboServiceBusNamespace.SelectedIndex == 0)
            {
                btnOk.Enabled = false;
                return;
            }

            if (!UsesRawConnectionStringEditor(connectionStringType, containsStsEndpoint) &&
                SelectedAuthMode == ServiceBusAuthMode.Entra)
            {
                btnOk.Enabled = !string.IsNullOrWhiteSpace(txtUri.Text) &&
                                BuildEntraNamespaceFromFields(Key ?? "Manual") != null;
                return;
            }

            if (UsesRawConnectionStringEditor(connectionStringType, containsStsEndpoint))
            {
                var parameters = ParseConnectionStringParts(txtUri.Text);
                var emulator = parameters.TryGetValue("UseDevelopmentEmulator", out var flag) && bool.TryParse(flag, out var enabled) && enabled;
                if (emulator != emulatorSelected)
                {
                    SetEmulatorChoices(emulator);
                    if (emulator)
                        SetService(SelectedService == NamespaceService.Custom ? NamespaceService.Custom : NamespaceService.ServiceBus);
                    else if (SelectedService == NamespaceService.ServiceBus)
                        SetService(null);
                    UpdateSelectedEntitiesUi(false);
                }
                btnOk.Enabled = SelectedService.HasValue && !string.IsNullOrWhiteSpace(txtUri.Text);
                if (string.IsNullOrWhiteSpace(txtUri.Text))
                {
                    return;
                }

                if (!parameters.ContainsKey(ConnectionStringTransportType))
                {
                    SetTransportSelection(TransportType.NetMessaging);
                    return;
                }
                if (Enum.TryParse<TransportType>(parameters[ConnectionStringTransportType], true, out var transportType))
                {
                    SetTransportSelection(transportType);
                }
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(txtUri.Text))
                {
                    try
                    {
                        BuildCurrentConnectionString();
                        var ns = ServiceBusNamespace.GetServiceBusNamespace(Key, ConnectionString, (message, async) => { });
                    }
                    catch
                    {
                        // ignore
                    }
                }

                if (SelectedAuthMode == ServiceBusAuthMode.Entra)
                {
                    btnOk.Enabled = !string.IsNullOrWhiteSpace(txtUri.Text);
                }
                else
                {
                    btnOk.Enabled = SelectedService.HasValue && !string.IsNullOrWhiteSpace(txtUri.Text) &&
                                !string.IsNullOrWhiteSpace(txtIssuerName.Text) &&
                                !string.IsNullOrWhiteSpace(txtIssuerSecret.Text);
                }
            }
        }

        private void cboServiceBusNamespace_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (ignoreSelectedIndexChange)
            {
                return;
            }

            GetSelectionState(out var connectionStringType, out var containsStsEndpoint, out var selectedNamespace);

            rememberNamespaceService.Checked = false;
            SetEmulatorChoices(false);
            SetService(selectedNamespace?.Selection?.Service);
            var customEntities = selectedNamespace?.Selection?.Service == NamespaceService.Custom
                ? selectedNamespace.Selection.Entities : MainForm.SingletonMainForm?.SelectedEntities ?? ConfigurationHelper.Entities;
            foreach (var entity in ConfigurationHelper.Entities)
                cboSelectedEntities.CheckBoxItems[entity].Checked = customEntities.Contains(entity);

            btnRename.Visible = false;
            btnDelete.Visible = false;
            btnSave.Visible = cboServiceBusNamespace.Text == EnterConnectionString;


            // SAS selected
            if (cboServiceBusNamespace.SelectedIndex == 0)
            {
                SetSelectedAuthMode(ServiceBusAuthMode.Sas);
                UpdateConnectionSettingsUi(connectionStringType, containsStsEndpoint);
                ClearConnectionFields();
                validation_TextChanged(sender, e);
                return;
            }

            if (cboServiceBusNamespace.Text == EnterConnectionString)
            {
                PopulateManualConnectionFields(connectionString);
                validation_TextChanged(sender, e);
                return;
            }

            if (selectedNamespace == null)
            {
                SetSelectedAuthMode(ServiceBusAuthMode.Sas);
                UpdateConnectionSettingsUi(connectionStringType, containsStsEndpoint);
                ClearConnectionFields();
                btnOk.Enabled = false;
                return;
            }

            btnSave.Visible = selectedNamespace.HasExternalCredentials ? !selectedNamespace.IsEntra : selectedNamespace.UserCreated;
            btnRename.Visible = btnDelete.Visible = selectedNamespace.UserCreated && !selectedNamespace.HasExternalCredentials;

            SetSelectedAuthMode(selectedNamespace.IsEntra
                ? ServiceBusAuthMode.Entra
                : ServiceBusAuthMode.Sas);
            UpdateConnectionSettingsUi(connectionStringType, containsStsEndpoint);
            ClearConnectionFields();

            if (UsesRawConnectionStringEditor(connectionStringType, containsStsEndpoint))
            {
                txtUri.Text = selectedNamespace.ConnectionString;
            }
            else
            {
                txtUri.Text = selectedNamespace.Uri;
                txtEntityPath.Text = selectedNamespace.EntityPath;

                if (selectedNamespace.IsEntra)
                {
                    cboTenantIds.Text = selectedNamespace.TenantId;
                    cboTenantIds.Visible = true;
                    txtIssuerName.Visible = false;
                }
                else
                {
                    txtIssuerName.Text = selectedNamespace.SharedAccessKeyName;
                    txtIssuerSecret.Text = selectedNamespace.SharedAccessKey;
                    txtIssuerName.Visible = true;
                    cboTenantIds.Visible = false;
                }
            }

            SetTransportSelection(selectedNamespace.TransportType);
            validation_TextChanged(sender, e);
        }

        private void cboAuthMode_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (ignoreAuthModeChange)
            {
                return;
            }

            var switchingToEntra = SelectedAuthMode == ServiceBusAuthMode.Entra;
            if (switchingToEntra && cboServiceBusNamespace.SelectedIndex == 0)
            {
                ignoreSelectedIndexChange = true;
                cboServiceBusNamespace.SelectedIndex = 1;
                ignoreSelectedIndexChange = false;
                btnSave.Visible = true;
            }

            var currentUri = txtUri.Text?.Trim() ?? string.Empty;

            if (switchingToEntra)
            {
                // Switching to Entra: extract endpoint and entity path from any raw connection string
                var endpoint = ExtractEndpoint(currentUri);
                var entityPath = ExtractEntityPath(currentUri);

                if (!string.IsNullOrWhiteSpace(endpoint))
                {
                    txtUri.Text = endpoint;
                }

                if (!string.IsNullOrWhiteSpace(entityPath) && string.IsNullOrWhiteSpace(txtEntityPath.Text))
                {
                    txtEntityPath.Text = entityPath;
                }

                // Clear SAS-specific fields when switching to Entra
                txtIssuerName.Text = string.Empty;
            }
            else if (cboServiceBusNamespace.Text == EnterConnectionString)
            {
                // Switching to SAS with the raw connection-string editor active: txtUri
                // currently holds just the Entra endpoint, which would otherwise be reused
                // verbatim as the SAS connection string.
                txtUri.Text = string.Empty;
                txtIssuerName.Text = string.Empty;
            }

            GetSelectionState(out var connectionStringType, out var containsStsEndpoint, out _);
            UpdateConnectionSettingsUi(connectionStringType, containsStsEndpoint);
            validation_TextChanged(sender, e);
        }

        internal static string ReplaceConnectionStringSetting(string connection, string name, string value, bool append)
        {
            var parts = connection.Split(';');
            var found = false;
            for (var i = 0; i < parts.Length; i++)
            {
                var separator = parts[i].IndexOf('=');
                if (separator < 0 || !string.Equals(parts[i].Substring(0, separator).Trim(), name, StringComparison.OrdinalIgnoreCase)) continue;
                parts[i] = value == null ? null : parts[i].Substring(0, separator + 1) + value;
                found = true;
            }
            var updated = string.Join(";", parts.Where(part => part != null));
            return found || !append || value == null ? updated : updated.TrimEnd(';') + ";" + name + "=" + value;
        }

        private void SetTransportSelection(TransportType transportType)
        {
            var previous = updatingTransportSelection;
            updatingTransportSelection = true;
            try { cboTransportType.SelectedItem = transportType; }
            finally { updatingTransportSelection = previous; }
        }

        private static string ChangeTransport(string connection, TransportType transport)
        {
            var value = ReplaceConnectionStringSetting(connection, ConnectionStringTransportType, transport.ToString(), true);
            if (ParseConnectionStringParts(value).TryGetValue(ConnectionStringRuntimePort, out var port) &&
                (port == DefaultAmqpRuntimePort || port == DefaultNetMessagingRuntimePort))
                value = ReplaceConnectionStringSetting(value, ConnectionStringRuntimePort,
                    transport == TransportType.Amqp ? DefaultAmqpRuntimePort : DefaultNetMessagingRuntimePort, false);
            return value;
        }

        private void cboTransportType_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (updatingTransportSelection) return;
            GetSelectionState(out var connectionStringType, out var containsStsEndpoint, out _);

            if (UsesRawConnectionStringEditor(connectionStringType, containsStsEndpoint))
            {
                if (string.IsNullOrEmpty(txtUri.Text))
                {
                    return;
                }
                if (!(cboTransportType.SelectedItem is TransportType transportType)) return;
                txtUri.Text = ChangeTransport(txtUri.Text, transportType);
            }
            else
            {
                validation_TextChanged(sender, e);
            }
        }

        private void ConnectForm_KeyPress(object sender, KeyPressEventArgs e)
        {
            e.Handled = e.KeyChar == '\r';
            if (e.Handled && btnOk.Enabled)
            {
                btnOk_Click(sender, null);
            }
        }

        private void button_MouseEnter(object sender, EventArgs e)
        {
            var control = sender as Control;
            if (control != null)
            {
                control.ForeColor = Color.White;
            }
        }

        private void button_MouseLeave(object sender, EventArgs e)
        {
            var control = sender as Control;
            if (control != null)
            {
                control.ForeColor = SystemColors.ControlText;
            }
        }

        private void clearButton_MouseLeave(object sender, EventArgs e)
        {
            var control = sender as Control;
            if (control != null)
            {
                control.ForeColor = Color.FromArgb(92, 125, 150);
            }
        }

        private void btnOpenQueueFilterForm_Click(object sender, EventArgs e)
        {
            using (var form = new FilterForm(QueueEntity, txtQueueFilterExpression.Text))
            {
                if (form.ShowDialog() == DialogResult.OK)
                {
                    txtQueueFilterExpression.Text = form.FilterExpression;
                }
                txtQueueFilterExpression.Focus();
            }
        }

        private void btnOpenTopicFilterForm_Click(object sender, EventArgs e)
        {
            using (var form = new FilterForm(TopicEntity, txtTopicFilterExpression.Text))
            {
                if (form.ShowDialog() == DialogResult.OK)
                {
                    txtTopicFilterExpression.Text = form.FilterExpression;
                }
                txtTopicFilterExpression.Focus();
            }
        }

        private void btnOpenSubscriptionFilterForm_Click(object sender, EventArgs e)
        {
            using (var form = new FilterForm(SubscriptionEntity, txtSubscriptionFilterExpression.Text))
            {
                if (form.ShowDialog() == DialogResult.OK)
                {
                    txtSubscriptionFilterExpression.Text = form.FilterExpression;
                }
                txtSubscriptionFilterExpression.Focus();
            }
        }

        private void btnClearQueueFilterExpression_Click(object sender, EventArgs e)
        {
            txtQueueFilterExpression.Text = null;
        }

        private void btnClearTopicFilterExpression_Click(object sender, EventArgs e)
        {
            txtTopicFilterExpression.Text = null;
        }

        private void btnClearSubscriptionFilterExpression_Click(object sender, EventArgs e)
        {
            txtSubscriptionFilterExpression.Text = null;
        }

        private void grouperServiceBusNamespaces_CustomPaint(PaintEventArgs e)
        {
            e.Graphics.DrawRectangle(new Pen(SystemColors.ActiveBorder, 1),
                cboServiceBusNamespace.Location.X - 1,
                cboServiceBusNamespace.Location.Y - 1,
                cboServiceBusNamespace.Size.Width + 1,
                cboServiceBusNamespace.Size.Height + 1);
        }

        private void grouperFilters_CustomPaint(PaintEventArgs e)
        {
            if (!cboSelectedEntities.Visible) return;
            e.Graphics.DrawRectangle(new Pen(SystemColors.ActiveBorder, 1),
                cboSelectedEntities.Location.X - 1,
                cboSelectedEntities.Location.Y - 1,
                cboSelectedEntities.Size.Width + 1,
                cboSelectedEntities.Size.Height + 1);
        }

        private void grouperServiceBusNamespaceSettings_CustomPaint(PaintEventArgs e)
        {
            var pen = new Pen(SystemColors.ActiveBorder, 1);
            e.Graphics.DrawRectangle(pen,
                cboAuthMode.Location.X - 1,
                cboAuthMode.Location.Y - 1,
                cboAuthMode.Size.Width + 1,
                cboAuthMode.Size.Height + 1);
            e.Graphics.DrawRectangle(pen,
                cboConnectivityMode.Location.X - 1,
                cboConnectivityMode.Location.Y - 1,
                cboConnectivityMode.Size.Width + 1,
                cboConnectivityMode.Size.Height + 1);
            e.Graphics.DrawRectangle(pen,
                cboTransportType.Location.X - 1,
                cboTransportType.Location.Y - 1,
                cboTransportType.Size.Width + 1,
                cboTransportType.Size.Height + 1);
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            try
            {
                var key = cboServiceBusNamespace.Text;
                var isNewServiceBusNamespace = (key == EnterConnectionString);

                BuildCurrentConnectionString();

                if (string.IsNullOrWhiteSpace(ConnectionString))
                {
                    MainForm.StaticWriteToLog(ConnectionStringCannotBeNull);
                    return;
                }

                var isEntra = SelectedAuthMode == ServiceBusAuthMode.Entra;
                var profile = isEntra ? ServiceBusNamespaceInstance
                    : ServiceBusNamespace.GetServiceBusNamespace(key, ConnectionString, MainForm.StaticWriteToLog);
                if (profile == null || profile.IsEntra != isEntra)
                {
                    MainForm.StaticWriteToLog("The format of the connection string is invalid.");
                    return;
                }

                if (!isNewServiceBusNamespace && serviceBusHelper.ServiceBusNamespaces.TryGetValue(key, out var stored) &&
                    stored.HasExternalCredentials)
                {
                    if (CurrentSelection == null || isEntra || ConnectionString != stored.ConnectionString)
                    {
                        MainForm.StaticWriteToLog("Choose a namespace service to save. Edit externally supplied credentials at their source.");
                        return;
                    }
                    stored.SaveExternalSelection(TwoFilesConfiguration.Create(configFileUse, MainForm.StaticWriteToLog), CurrentSelection);
                    return;
                }

                profile.Selection = isEntra ? null : CurrentSelection;
                var host = profile.FullyQualifiedNamespace;
                if (!profile.IsEntra && !profile.UseDevelopmentEmulator)
                {
                    try
                    {
                        var builder = ServiceBusNamespace.CreateLegacyConnectionStringBuilder(ConnectionString);
                        host = builder.Endpoints.FirstOrDefault()?.Host;
                    }
                    catch (Exception)
                    {
                        MainForm.StaticWriteToLog("The format of the connection string is invalid.");
                        return;
                    }
                }
                if (string.IsNullOrWhiteSpace(host))
                {
                    MainForm.StaticWriteToLog(InvalidEndpointMessage);
                    return;
                }

                var index = host.IndexOf(".", StringComparison.Ordinal);

                if (isNewServiceBusNamespace)
                {
                    key = index > 0 ? CultureInfo.CurrentCulture.TextInfo.ToTitleCase(host.Substring(0, index)) : "MyNamespace";

                    using (var parameterForm = new ParameterForm("Enter the key for the Service Bus namespace",
                        new List<string> { "Key" },
                        new List<string> { key },
                        new List<bool> { false }))
                    {
                        if (parameterForm.ShowDialog() != DialogResult.OK)
                        {
                            return;
                        }

                        key = parameterForm.ParameterValues[0];
                    }
                }

                if (string.IsNullOrWhiteSpace(key))
                {
                    MainForm.StaticWriteToLog("The key of the Service Bus namespace cannot be null.");
                    return;
                }

                var value = ConnectionString;

                try
                {
                    if (isNewServiceBusNamespace)
                    {
                        ConfigurationHelper.AddServiceBusNamespace(configFileUse, key, value, MainForm.StaticWriteToLog, profile.Selection);
                    }
                    else
                    {
                        ConfigurationHelper.UpdateServiceBusNamespace(configFileUse, key, key, value, MainForm.StaticWriteToLog, profile.Selection);
                    }
                }
                catch (ArgumentNullException ex)
                {
                    MainForm.StaticWriteToLog(ex.Message);
                    return;
                }

                profile.UserCreated = ServiceBusNamespace.IsUserCreatedKey(key);
                serviceBusHelper.ServiceBusNamespaces[key] = profile;

                cboServiceBusNamespace.Items.Clear();
                cboServiceBusNamespace.Items.Add(SelectServiceBusNamespace);
                cboServiceBusNamespace.Items.Add(EnterConnectionString);

                // ReSharper disable once CoVariantArrayConversion
                cboServiceBusNamespace.Items.AddRange(serviceBusHelper.ServiceBusNamespaces.Keys.OrderBy(s => s).ToArray());
                cboServiceBusNamespace.Text = key;
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        void HandleException(Exception ex)
        {
            if (string.IsNullOrWhiteSpace(ex?.Message))
            {
                return;
            }
            MainForm.StaticWriteToLog(string.Format(CultureInfo.CurrentCulture, ExceptionFormat, ex.Message));
            if (!string.IsNullOrWhiteSpace(ex.InnerException?.Message))
            {
                MainForm.StaticWriteToLog(string.Format(CultureInfo.CurrentCulture, InnerExceptionFormat, ex.InnerException.Message));
            }
        }

        private void btnRename_Click(object sender, EventArgs e)
        {
            var ns = serviceBusHelper.ServiceBusNamespaces[cboServiceBusNamespace.Text];
            var key = cboServiceBusNamespace.Text;

            using (var parameterForm = new ParameterForm("Enter the new key for the Service Bus namespace",
                   new List<string> { "Key" },
                   new List<string> { key },
                   new List<bool> { false }))
            {
                if (parameterForm.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                var newKey = parameterForm.ParameterValues[0];
                if (newKey == key)
                {
                    MainForm.StaticWriteToLog("The new key of the Service Bus namespace was the same as before.");
                    return;
                }

                var existingKeys = serviceBusHelper.ServiceBusNamespaces.Keys;
                if (existingKeys.Contains(newKey))
                {
                    MainForm.StaticWriteToLog("A Service Bus namespace key must be unique");
                    return;
                }

                if (string.IsNullOrWhiteSpace(newKey))
                {
                    MainForm.StaticWriteToLog("The key of the Service Bus namespace cannot be null.");
                    return;
                }

                var itemIndex = cboServiceBusNamespace.SelectedIndex;
                ConfigurationHelper.UpdateServiceBusNamespace(configFileUse, key, newKey, newValue: null, MainForm.StaticWriteToLog);

                ignoreSelectedIndexChange = true;
                serviceBusHelper.ServiceBusNamespaces.Remove(key);
                serviceBusHelper.ServiceBusNamespaces[newKey] = ns;
                cboServiceBusNamespace.Items[itemIndex] = newKey.GetHashCode();
                cboServiceBusNamespace.Items[itemIndex] = newKey;
                cboServiceBusNamespace.Text = newKey;
                ignoreSelectedIndexChange = false;

                MainForm.StaticWriteToLog($"Renamed '{key}' to '{newKey}'");
            }
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            var key = cboServiceBusNamespace.Text;
            using (var deleteForm = new DeleteForm($"Really delete Service Bus Namespace '{cboServiceBusNamespace.Text}'?"))
            {
                if (deleteForm.ShowDialog() == DialogResult.OK)
                {
                    ConfigurationHelper.RemoveServiceBusNamespace(configFileUse, key, MainForm.StaticWriteToLog);
                    cboServiceBusNamespace.Items.RemoveAt(cboServiceBusNamespace.SelectedIndex);
                    cboServiceBusNamespace.SelectedIndex = 0;

                    serviceBusHelper.ServiceBusNamespaces.Remove(key);
                }
            }
        }

        #endregion
    }
}
