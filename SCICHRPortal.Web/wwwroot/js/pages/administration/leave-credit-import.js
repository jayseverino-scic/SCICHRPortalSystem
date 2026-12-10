(function ($) {
    'use strict';

    const api = new ApiHelper();
    const endpoint = 'Authenticated/LeaveCredit';
    const element = document.getElementById('leave-credit-import-modal');
    const modal = bootstrap.Modal.getOrCreateInstance(element, { backdrop: 'static', keyboard: false });
    const form = $('#leave-credit-import-form');
    const fileInput = $('#leave-credit-import-file');
    const status = $('#leave-credit-import-status');
    let importing = false;

    const setStatus = (message, error = false) => status.text(message).toggleClass('is-error', error);
    const updateControls = () => {
        form.find('input, button').prop('disabled', importing);
        $('#leave-credit-import-submit').prop('disabled', importing || !fileInput[0].files.length)
            .text(importing ? 'Importing...' : 'Import');
        $('#leave-credit-import').prop('disabled', importing);
        if (importing) form.attr('aria-busy', 'true');
        else form.removeAttr('aria-busy');
    };

    const errorMessage = async response => {
        if (response.status >= 500) return 'The server could not complete the import.';
        if (response.status === 403) return 'Administrator access is required.';
        const body = await response.text();
        try {
            const parsed = JSON.parse(body);
            return parsed.message || parsed.Message || (parsed.errors && Object.values(parsed.errors).flat().join(' ')) || 'The request failed.';
        } catch (_) { return body || 'The request failed.'; }
    };

    const clearResults = () => {
        setStatus('');
        $('#leave-credit-import-errors').prop('hidden', true).find('tbody').empty();
    };

    const onImport = async event => {
        event.preventDefault();
        if (importing) return;
        const file = fileInput[0].files[0];
        if (!file || !/\.xlsx$/i.test(file.name) || file.size === 0 || file.size > 10 * 1024 * 1024) {
            setStatus('Select a non-empty .xlsx file no larger than 10 MiB.', true);
            return;
        }
        clearResults();
        importing = true;
        updateControls();
        setStatus('Importing OB records. Please wait for the final result.');
        let uncertain = true;
        try {
            const response = await api.postForm({
                url: `${endpoint}/Import`, data: { file }, requesterName: $('#current-user').text(),
                requestOrigin: 'Leave Credit Excel Import', requestSystem: 'SCIC HR Portal'
            });
            if (!response.ok) {
                uncertain = response.status >= 500;
                throw new Error(await errorMessage(response));
            }
            const result = await response.json();
            if (!Number.isInteger(result.totalRows) || !Number.isInteger(result.imported) || !Number.isInteger(result.rejected) ||
                result.totalRows < 0 || result.totalRows > 1000 || result.imported < 0 || result.rejected < 0 ||
                result.totalRows !== result.imported + result.rejected || !Array.isArray(result.errors) || result.errors.length !== result.rejected ||
                result.errors.some(error => !Number.isInteger(error.rowNumber) || typeof error.employeeNo !== 'string' || typeof error.message !== 'string'))
                throw new Error('The server did not return a complete import report.');
            uncertain = false;
            const body = $('#leave-credit-import-errors tbody').empty();
            for (const error of result.errors) {
                $('<tr>').append($('<td>').text(error.rowNumber), $('<td>').text(error.employeeNo), $('<td>').text(error.message)).appendTo(body);
            }
            $('#leave-credit-import-errors').prop('hidden', result.rejected === 0);
            setStatus(`${result.imported} imported; ${result.rejected} rejected.` +
                (result.rejected ? ' Correct the rejected rows and upload a file containing only those rows.' : ' Import complete.'));
            fileInput.val('');
            $(document).trigger('leave-credit:imported');
            if (result.imported) toastr.success(`${result.imported} Leave Credit records imported.`);
            else toastr.warning('No records were imported. Review the rejected rows.');
        } catch (error) {
            setStatus((error.message || 'The import could not be completed.') +
                (uncertain ? ' Some rows may already have been saved. Review the refreshed list before retrying.' : ''), true);
            if (uncertain) $(document).trigger('leave-credit:imported');
        } finally {
            importing = false;
            updateControls();
        }
    };

    const downloadTemplate = async () => {
        const button = $('#leave-credit-template').prop('disabled', true);
        try {
            const response = await api.get({ url: `${endpoint}/ImportTemplate` });
            if (!response.ok) throw new Error(await errorMessage(response));
            const url = URL.createObjectURL(await response.blob());
            const link = document.createElement('a');
            link.href = url;
            link.download = 'LeaveCreditImportTemplate.xlsx';
            document.body.appendChild(link);
            link.click();
            link.remove();
            window.setTimeout(() => URL.revokeObjectURL(url), 0);
        } catch (error) {
            $('#leave-credit-page-status').text(error.message || 'The template could not be downloaded.');
        } finally { button.prop('disabled', false); }
    };

    const initialize = () => {
        $('#leave-credit-import').on('click', () => {
            if (importing) return;
            fileInput.val('');
            clearResults();
            updateControls();
            modal.show();
        });
        $('#leave-credit-template').on('click', downloadTemplate);
        fileInput.on('change', () => { clearResults(); updateControls(); });
        form.on('submit', onImport);
        element.addEventListener('hide.bs.modal', event => { if (importing) event.preventDefault(); });
        element.addEventListener('shown.bs.modal', () => {
            $('.modal-backdrop').last().addClass('leave-credit-backdrop');
            fileInput.trigger('focus');
        });
        element.addEventListener('hidden.bs.modal', () => $('#leave-credit-import').trigger('focus'));
    };

    $(initialize);
})(jQuery);
